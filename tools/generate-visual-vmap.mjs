import { execFileSync } from "node:child_process";
import { mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { randomUUID } from "node:crypto";

const __dirname = dirname(fileURLToPath(import.meta.url));
const repoRoot = join(__dirname, "..");
const cs2Root = process.env.CS2_ROOT || "C:\\Program Files (x86)\\Steam\\steamapps\\common\\Counter-Strike Global Offensive";
const dmxconvert = join(cs2Root, "game\\bin\\win64\\dmxconvert.exe");
const baseMap = join(cs2Root, "content\\csgo\\maps\\editor\\toolscene_default.vmap");
const meshSourceMap = join(cs2Root, "content\\csgo\\maps\\templates\\template_defuse.vmap");
const outMap = join(repoRoot, "addon\\content\\csgo_addons\\cs2_tactical_execute\\maps\\cte_banana_execute.vmap");
const tempBase = join(process.env.TEMP || repoRoot, "cte_base_keyvalues2.vmap");
const tempMeshSource = join(process.env.TEMP || repoRoot, "cte_mesh_source_keyvalues2.vmap");

const MATERIAL = "materials/dev/reflectivity_30.vmat";
const SOURCE_BOX_SIZE = [32, 32, 32];

function convertToText(input, output) {
  execFileSync(dmxconvert, ["-i", input, "-o", output, "-oe", "keyvalues2", "-of", "vmap"], {
    stdio: "pipe",
  });
}

function findMatchingBrace(text, openBraceIndex) {
  let depth = 0;
  let inString = false;
  for (let i = openBraceIndex; i < text.length; i += 1) {
    const ch = text[i];
    const prev = text[i - 1];
    if (ch === '"' && prev !== "\\") {
      inString = !inString;
    }
    if (inString) {
      continue;
    }
    if (ch === "{") {
      depth += 1;
    } else if (ch === "}") {
      depth -= 1;
      if (depth === 0) {
        return i;
      }
    }
  }
  throw new Error("Could not find matching brace");
}

function extractFirstBlock(text, typeName) {
  const marker = `"${typeName}"`;
  const markerIndex = text.indexOf(marker);
  if (markerIndex < 0) {
    throw new Error(`Could not find ${typeName}`);
  }
  const open = text.indexOf("{", markerIndex);
  const close = findMatchingBrace(text, open);
  return text.slice(markerIndex, close + 1);
}

function extractBlocks(text, typeName) {
  const blocks = [];
  const marker = `"${typeName}"`;
  let searchIndex = 0;
  while (searchIndex < text.length) {
    const markerIndex = text.indexOf(marker, searchIndex);
    if (markerIndex < 0) {
      break;
    }
    const open = text.indexOf("{", markerIndex);
    const close = findMatchingBrace(text, open);
    blocks.push(text.slice(markerIndex, close + 1));
    searchIndex = close + 1;
  }
  return blocks;
}

function pickCleanBoxMeshTemplate(text) {
  const candidates = extractBlocks(text, "CMapMesh");
  const mesh = candidates.find(
    (block) =>
      block.includes('"visexclude" "bool" "0"') &&
      block.includes("materials/models/props_junk/trashclusters01.vmat") &&
      block.includes('"size" "int" "8"'),
  );
  if (!mesh) {
    throw new Error("Could not find a clean visible cube CMapMesh template");
  }
  return mesh;
}

function findWorldChildrenClose(text) {
  const worldIndex = text.indexOf('"world" "CMapWorld"');
  const childrenIndex = text.indexOf('"children" "element_array"', worldIndex);
  const openBracket = text.indexOf("[", childrenIndex);
  let depth = 0;
  let inString = false;
  for (let i = openBracket; i < text.length; i += 1) {
    const ch = text[i];
    const prev = text[i - 1];
    if (ch === '"' && prev !== "\\") {
      inString = !inString;
    }
    if (inString) {
      continue;
    }
    if (ch === "[") {
      depth += 1;
    } else if (ch === "]") {
      depth -= 1;
      if (depth === 0) {
        return i;
      }
    }
  }
  throw new Error("Could not find world children closing bracket");
}

function refId() {
  const bytes = Array.from({ length: 8 }, () => Math.floor(Math.random() * 256));
  return `0x${bytes.map((b) => b.toString(16).padStart(2, "0")).join("")}`;
}

let nodeId = 1000;
function nextNode() {
  nodeId += 1;
  return nodeId;
}

function replaceIds(block) {
  return block
    .replace(/"id" "elementid" "[^"]+"/g, () => `"id" "elementid" "${randomUUID()}"`)
    .replace(/"nodeID" "int" "\d+"/, () => `"nodeID" "int" "${nextNode()}"`)
    .replace(/"referenceID" "uint64" "0x[0-9a-fA-F]+"/, () => `"referenceID" "uint64" "${refId()}"`);
}

function setSingleProperty(block, name, type, value) {
  const pattern = new RegExp(`"${name}" "${type}" "[^"]*"`);
  return block.replace(pattern, `"${name}" "${type}" "${value}"`);
}

function replaceStringArray(block, name, values) {
  const marker = `"${name}" "string_array"`;
  const start = block.indexOf(marker);
  if (start < 0) {
    throw new Error(`Could not find ${name} string_array`);
  }
  const open = block.indexOf("[", start);
  let depth = 0;
  let inString = false;
  for (let i = open; i < block.length; i += 1) {
    const ch = block[i];
    const prev = block[i - 1];
    if (ch === '"' && prev !== "\\") {
      inString = !inString;
    }
    if (inString) {
      continue;
    }
    if (ch === "[") {
      depth += 1;
    } else if (ch === "]") {
      depth -= 1;
      if (depth === 0) {
        const lineStart = block.lastIndexOf("\n", start) + 1;
        const indent = block.slice(lineStart, start).match(/^\s*/)?.[0] || "";
        const itemIndent = `${indent}\t`;
        const replacement = `${marker} \n${indent}[\n${values
          .map((value, index) => `${itemIndent}"${value}"${index < values.length - 1 ? "," : ""}`)
          .join("\n")}\n${indent}]`;
        return `${block.slice(0, start)}${replacement}${block.slice(i + 1)}`;
      }
    }
  }
  throw new Error(`Could not replace ${name} string_array`);
}

function cloneMesh(template, mesh) {
  let block = replaceIds(template);
  block = setSingleProperty(block, "visexclude", "bool", "0");
  block = setSingleProperty(block, "disableShadows", "int", "0");
  block = setSingleProperty(block, "renderAmt", "int", "255");
  block = replaceStringArray(block, "materials", [mesh.material || MATERIAL]);
  block = setSingleProperty(block, "tintColor", "color", mesh.tint || "255 255 255 255");
  block = setSingleProperty(block, "origin", "vector3", `${mesh.origin[0]} ${mesh.origin[1]} ${mesh.origin[2]}`);
  block = setSingleProperty(block, "angles", "qangle", `${mesh.angles?.[0] || 0} ${mesh.angles?.[1] || 0} ${mesh.angles?.[2] || 0}`);
  block = setSingleProperty(block, "scales", "vector3", `${mesh.scales[0]} ${mesh.scales[1]} ${mesh.scales[2]}`);
  return block;
}

function box(label, origin, size, angles, tint, material = MATERIAL) {
  return {
    label,
    origin,
    scales: size.map((value, index) => Number((value / SOURCE_BOX_SIZE[index]).toFixed(4))),
    angles,
    tint,
    material,
  };
}

function entityBlock(entity) {
  const props = [
    ["classname", entity.classname],
    ["targetname", entity.targetname || ""],
    ...Object.entries(entity.props || {}),
  ];
  const propLines = props
    .map(([key, value]) => `\t\t\t\t\t"${key}" "string" "${String(value).replace(/"/g, '\\"')}"`)
    .join("\n");

  return `\t\t\t"CMapEntity"
\t\t\t{
\t\t\t\t"id" "elementid" "${randomUUID()}"
\t\t\t\t"nodeID" "int" "${nextNode()}"
\t\t\t\t"referenceID" "uint64" "${refId()}"
\t\t\t\t"children" "element_array" 
\t\t\t\t[
\t\t\t\t]
\t\t\t\t"variableTargetKeys" "string_array" 
\t\t\t\t[
\t\t\t\t]
\t\t\t\t"variableNames" "string_array" 
\t\t\t\t[
\t\t\t\t]
\t\t\t\t"relayPlugData" "DmePlugList"
\t\t\t\t{
\t\t\t\t\t"id" "elementid" "${randomUUID()}"
\t\t\t\t\t"names" "string_array" 
\t\t\t\t\t[
\t\t\t\t\t]
\t\t\t\t\t"dataTypes" "int_array" 
\t\t\t\t\t[
\t\t\t\t\t]
\t\t\t\t\t"plugTypes" "int_array" 
\t\t\t\t\t[
\t\t\t\t\t]
\t\t\t\t\t"descriptions" "string_array" 
\t\t\t\t\t[
\t\t\t\t\t]
\t\t\t\t}

\t\t\t\t"connectionsData" "element_array" 
\t\t\t\t[
\t\t\t\t]
\t\t\t\t"entity_properties" "EditGameClassProps"
\t\t\t\t{
\t\t\t\t\t"id" "elementid" "${randomUUID()}"
${propLines}
\t\t\t\t}

\t\t\t\t"hitNormal" "vector3" "0 0 1"
\t\t\t\t"isProceduralEntity" "bool" "0"
\t\t\t\t"origin" "vector3" "${entity.origin[0]} ${entity.origin[1]} ${entity.origin[2]}"
\t\t\t\t"angles" "qangle" "${entity.angles?.[0] || 0} ${entity.angles?.[1] || 0} ${entity.angles?.[2] || 0}"
\t\t\t\t"scales" "vector3" "${entity.scales?.[0] || 1} ${entity.scales?.[1] || 1} ${entity.scales?.[2] || 1}"
\t\t\t\t"transformLocked" "bool" "0"
\t\t\t\t"force_hidden" "bool" "${entity.hidden ? 1 : 0}"
\t\t\t\t"editorOnly" "bool" "${entity.editorOnly ? 1 : 0}"
\t\t\t\t"customVisGroup" "string" ""
\t\t\t\t"randomSeed" "int" "${Math.floor(Math.random() * 2147483647)}"
\t\t\t}`;
}

const bananaSeams = [
  ...Array.from({ length: 11 }, (_, index) =>
    box(`banana_cross_seam_${index}`, [20, -875 + index * 78, 3], [360, 8, 6], [0, 24, 0], "62 50 39 255"),
  ),
  box("banana_left_center_seam", [-70, -525, 4], [8, 820, 6], [0, 25, 0], "62 50 39 255"),
  box("banana_right_center_seam", [125, -425, 4], [8, 690, 6], [0, 16, 0], "62 50 39 255"),
];

const siteSeams = [
  ...Array.from({ length: 7 }, (_, index) =>
    box(`site_cross_seam_${index}`, [260, 55 + index * 92, 4], [720, 8, 6], [0, 6, 0], "58 48 39 255"),
  ),
  ...Array.from({ length: 6 }, (_, index) =>
    box(`site_long_seam_${index}`, [-70 + index * 135, 330, 4], [8, 610, 6], [0, 6, 0], "58 48 39 255"),
  ),
];

const meshes = [
  // Ground plates: Banana into B, with seams layered over them for readable tiling.
  box("lower_banana_floor", [40, -640, -18], [460, 1030, 36], [0, 27, 0], "109 92 69 255"),
  box("banana_entry_floor", [95, -170, -18], [520, 540, 36], [0, 13, 0], "119 97 70 255"),
  box("b_site_floor", [280, 305, -18], [850, 720, 36], [0, 6, 0], "111 80 60 255"),
  box("ct_apron_floor", [260, 705, -18], [800, 300, 36], [0, 2, 0], "84 75 59 255"),
  ...bananaSeams,
  ...siteSeams,

  // Banana corridor walls.
  box("banana_left_wall", [-270, -620, 122], [78, 1080, 244], [0, 27, 0], "188 143 94 255"),
  box("banana_right_wall", [338, -565, 122], [78, 940, 244], [0, 24, 0], "139 101 72 255"),
  box("entry_left_wall", [-190, -135, 132], [72, 540, 264], [0, 8, 0], "205 156 98 255"),
  box("entry_right_wall", [485, -105, 132], [72, 560, 264], [0, 12, 0], "133 91 66 255"),
  box("banana_left_wall_cap", [-302, -635, 248], [92, 1090, 26], [0, 27, 0], "122 72 48 255"),
  box("banana_right_wall_cap", [368, -565, 248], [92, 940, 26], [0, 24, 0], "116 67 45 255"),

  // B-site enclosure and backdrop massing.
  box("coffins_back_wall", [90, 70, 158], [72, 760, 316], [0, 82, 0], "151 111 78 255"),
  box("oranges_back_wall", [560, 235, 158], [72, 800, 316], [0, -20, 0], "188 125 82 255"),
  box("ct_back_wall", [290, 755, 142], [880, 78, 284], [0, 4, 0], "103 83 64 255"),
  box("ruins_left_wall", [-185, 540, 146], [72, 450, 292], [0, 9, 0], "125 90 68 255"),
  box("site_arch_mass", [145, 10, 248], [290, 80, 116], [0, 82, 0], "105 75 57 255"),
  box("coffins_wall_cap", [65, 68, 322], [92, 760, 32], [0, 82, 0], "123 72 48 255"),
  box("oranges_wall_cap", [590, 235, 322], [92, 800, 32], [0, -20, 0], "148 75 49 255"),
  box("ct_wall_cap", [290, 785, 300], [880, 90, 32], [0, 4, 0], "119 68 47 255"),

  // Cover silhouettes that should read from the director camera.
  box("coffins", [-120, 320, 72], [245, 96, 144], [0, 7, 0], "102 75 55 255"),
  box("coffins_lid", [-120, 320, 154], [260, 108, 20], [0, 7, 0], "69 59 48 255"),
  box("oranges", [375, 300, 82], [220, 125, 164], [0, -12, 0], "153 84 48 255"),
  box("oranges_top", [375, 300, 174], [230, 135, 20], [0, -12, 0], "190 116 53 255"),
  box("new_box", [275, 610, 76], [225, 120, 152], [0, 8, 0], "96 78 58 255"),
  box("car_logs_cover", [150, -570, 44], [210, 92, 88], [0, 22, 0], "126 92 60 255"),
  box("sandbags", [70, -300, 38], [225, 84, 76], [0, 12, 0], "156 134 90 255"),
  box("first_oranges_stack", [470, 390, 58], [145, 118, 116], [0, -12, 0], "172 92 49 255"),

  // Roofs and warm Italian facade hints visible in the high 3/4 composition.
  box("left_roof", [-320, 35, 330], [390, 245, 44], [0, 8, 0], "179 91 50 255"),
  box("right_roof", [625, 430, 330], [390, 245, 44], [0, -20, 0], "174 86 49 255"),
  box("ct_roof", [265, 850, 318], [560, 165, 42], [0, 4, 0], "142 73 48 255"),

  // Diegetic planning marks: route arrow plus contact lane, built as thin geometry.
  box("route_lower_banana", [18, -780, 12], [34, 335, 8], [0, 25, 0], "35 205 184 255"),
  box("route_mid_banana", [70, -455, 12], [34, 310, 8], [0, 14, 0], "35 205 184 255"),
  box("route_b_entry", [130, -160, 12], [34, 250, 8], [0, 5, 0], "35 205 184 255"),
  box("route_arrow_left", [145, 5, 12], [32, 120, 8], [0, -38, 0], "35 205 184 255"),
  box("route_arrow_right", [185, 5, 12], [32, 120, 8], [0, 44, 0], "35 205 184 255"),
  box("contact_lane_pulse", [260, 55, 14], [380, 44, 8], [0, 6, 0], "240 167 67 255"),
];

const markers = [
  ["cte_marker_lower_banana", [0, -900, 64]],
  ["cte_marker_logs", [-140, -660, 64]],
  ["cte_marker_car", [150, -570, 64]],
  ["cte_marker_sandbags", [70, -300, 64]],
  ["cte_marker_banana_entry", [80, -40, 64]],
  ["cte_marker_b_site", [220, 280, 64]],
  ["cte_marker_coffins", [-120, 320, 64]],
  ["cte_marker_oranges", [370, 300, 64]],
  ["cte_marker_ct", [280, 610, 64]],
  ["cte_marker_ruins", [-70, 610, 64]],
];

const entities = [
  {
    classname: "point_script",
    targetname: "cte_controller",
    origin: [0, -980, 96],
    props: {
      cs_script: "scripts/cte_visual_director.vjs",
    },
  },
  {
    classname: "point_camera",
    targetname: "cte_camera_director_planning",
    origin: [-640, -1120, 860],
    angles: [52, 38, 0],
    props: {
      FOV: "40",
    },
  },
  {
    classname: "point_camera",
    targetname: "cte_camera_director_contact",
    origin: [-500, -760, 650],
    angles: [50, 36, 0],
    props: {
      FOV: "38",
    },
  },
  {
    classname: "point_camera",
    targetname: "cte_camera_director_plant",
    origin: [-420, -540, 610],
    angles: [48, 42, 0],
    props: {
      FOV: "38",
    },
  },
  ...markers.map(([targetname, origin]) => ({
    classname: "info_target",
    targetname,
    origin,
  })),
  // Temporary spawn points so the generated map is openable/playable before final Hammer placement.
  { classname: "info_player_terrorist", targetname: "cte_spawn_t_1", origin: [0, -900, 16], angles: [0, 20, 0] },
  { classname: "info_player_terrorist", targetname: "cte_spawn_t_2", origin: [-80, -820, 16], angles: [0, 20, 0] },
  { classname: "info_player_terrorist", targetname: "cte_spawn_t_3", origin: [80, -820, 16], angles: [0, 20, 0] },
  { classname: "info_player_counterterrorist", targetname: "cte_spawn_ct_1", origin: [-120, 320, 16], angles: [0, 210, 0] },
  { classname: "info_player_counterterrorist", targetname: "cte_spawn_ct_2", origin: [370, 300, 16], angles: [0, 210, 0] },
  { classname: "info_player_counterterrorist", targetname: "cte_spawn_ct_3", origin: [280, 610, 16], angles: [0, 210, 0] },
  {
    classname: "func_bomb_target",
    targetname: "cte_b_site_plant_zone",
    origin: [220, 280, 16],
    scales: [2, 2, 1],
  },
];

convertToText(baseMap, tempBase);
convertToText(meshSourceMap, tempMeshSource);

let baseText = readFileSync(tempBase, "utf8")
  .replace(/"position" "vector3" "[^"]+"/, '"position" "vector3" "-640 -1120 860"')
  .replace(/"lookat" "vector3" "[^"]+"/, '"lookat" "vector3" "120 -40 88"');
const meshText = readFileSync(tempMeshSource, "utf8");
const meshTemplate = pickCleanBoxMeshTemplate(meshText);
const generated = [
  ...meshes.map((mesh) => cloneMesh(meshTemplate, mesh)),
  ...entities.map((entity) => entityBlock(entity)),
].join(",\n");

const close = findWorldChildrenClose(baseText);
baseText = `${baseText.slice(0, close)}${baseText[close - 1] === "[" ? "" : ","}
${generated}
${baseText.slice(close)}`;

mkdirSync(dirname(outMap), { recursive: true });
writeFileSync(outMap, baseText, "utf8");

console.log(`Generated ${outMap}`);
