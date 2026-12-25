import { mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const __dirname = dirname(fileURLToPath(import.meta.url));
const repoRoot = join(__dirname, "..");
const dataPath = join(repoRoot, "data", "inferno-banana-execute.json");
const outPath = join(repoRoot, "official-inferno", "cfg", "cte_inferno_tactical_spike.cfg");

const scenario = JSON.parse(readFileSync(dataPath, "utf8"));
const cameras = new Map(scenario.cameraPresets.map((camera) => [camera.id, camera]));
const nodes = new Map(scenario.nodes.map((node) => [node.id, node]));
const MAX_ALIAS_COMMAND_TEXT = 180;
let aliasSuffix = 0;
const ACTOR_BACK_CAMERA_DISTANCE = 150;
const ACTOR_BACK_CAMERA_HEIGHT = 96;
const ACTOR_LOOK_HEIGHT = 64;
const ACTOR_BACK_CAMERA_FOV = 70;
const DEFAULT_CT_LOOK_TARGETS = new Map([
  ["ct_coffins_hold", "banana_entry"],
  ["ct_site_anchor", "banana_entry"],
  ["ct_rotator", "b_site"]
]);
const ACTOR_BACK_ALIASES = new Map([
  ["t_entry", "cte_back_entry"],
  ["t_support", "cte_back_support"],
  ["t_igl_bomb", "cte_back_bomb"],
  ["ct_coffins_hold", "cte_back_coffins"],
  ["ct_site_anchor", "cte_back_oranges"],
  ["ct_rotator", "cte_back_ct"]
]);

function quoteConsole(value) {
  return String(value).replace(/\\/g, "\\\\").replace(/"/g, "'");
}

function echo(text) {
  return `echo [CTE] ${quoteConsole(text)}`;
}

function degrees(radians) {
  return radians * (180 / Math.PI);
}

function roundCoord(value) {
  return Math.round(value * 10) / 10;
}

function alias(lines, name, commands) {
  const commandList = Array.isArray(commands) ? commands : [commands];
  const commandText = commandList.join("; ");
  if (commandText.length > MAX_ALIAS_COMMAND_TEXT && commandList.length > 1) {
    const chunkNames = [];
    let chunk = [];

    for (const command of commandList) {
      const nextChunk = [...chunk, command];
      if (nextChunk.join("; ").length > MAX_ALIAS_COMMAND_TEXT && chunk.length > 0) {
        const chunkName = `${name}_${aliasSuffix += 1}`;
        chunkNames.push(chunkName);
        alias(lines, chunkName, chunk);
        chunk = [command];
      } else {
        chunk = nextChunk;
      }
    }

    if (chunk.length > 0) {
      const chunkName = `${name}_${aliasSuffix += 1}`;
      chunkNames.push(chunkName);
      alias(lines, chunkName, chunk);
    }

    alias(lines, name, chunkNames);
    return;
  }
  lines.push(`alias ${name} "${quoteConsole(commandText)}"`);
}

function directorCameraCommandFromSpec(label, specGoto) {
  const { position, angles, fov } = specGoto;
  const [x, y, z] = position;
  const [pitch, yaw] = angles;
  return [
    "sv_cheats 1",
    "jointeam 1",
    "spec_mode 6",
    `spec_goto ${x} ${y} ${z} ${pitch} ${yaw}`,
    "cl_drawhud 0",
    "r_drawviewmodel 0",
    fov ? `fov_cs_debug ${fov}` : undefined,
    echo(`${label} director camera`)
  ].filter(Boolean);
}

function directorCameraCommand(camera) {
  if (!camera.specGoto) {
    return [
      "cte_capture_mode",
      echo(`${camera.label} camera has not been captured yet.`),
      echo("Move to the intended view, run cte_capture_camera, then paste the values into data/inferno-banana-execute.json.")
    ];
  }

  return directorCameraCommandFromSpec(camera.label, camera.specGoto);
}

function renderCameraCommand(camera) {
  if (!camera.specGoto) {
    return [];
  }
  const { position, angles } = camera.specGoto;
  return [`r_setpos ${position.join(" ")} ${angles.join(" ")}`, "r_camerapos"];
}

function setposPlayerCommand(playerIndex, nodeId) {
  const node = nodes.get(nodeId);
  if (!node) {
    throw new Error(`Missing node ${nodeId}`);
  }
  const [x, y, z] = node.pos;
  return `setpos_player ${playerIndex} ${x} ${y} ${z + 64} 1024`;
}

function stageActorCommands(firstPlayerSlot) {
  return [
    "sv_cheats 1",
    setposPlayerCommand(firstPlayerSlot + 0, "lower_banana"),
    setposPlayerCommand(firstPlayerSlot + 1, "logs"),
    setposPlayerCommand(firstPlayerSlot + 2, "car"),
    setposPlayerCommand(firstPlayerSlot + 3, "coffins"),
    setposPlayerCommand(firstPlayerSlot + 4, "oranges"),
    setposPlayerCommand(firstPlayerSlot + 5, "ct"),
    "bot_stop all",
    "bot_dont_shoot 1",
    "bot_zombie 1"
  ];
}

function actorBackCameraSpec(actor) {
  const home = nodes.get(actor.homeNode);
  const targetId = actor.targetNode || DEFAULT_CT_LOOK_TARGETS.get(actor.id);
  const target = nodes.get(targetId);
  if (!home || !target) {
    return undefined;
  }

  const [homeX, homeY, homeZ] = home.pos;
  const [targetX, targetY, targetZ] = target.pos;
  const forwardX = targetX - homeX;
  const forwardY = targetY - homeY;
  const forwardDistance = Math.hypot(forwardX, forwardY) || 1;
  const cameraX = homeX - (forwardX / forwardDistance) * ACTOR_BACK_CAMERA_DISTANCE;
  const cameraY = homeY - (forwardY / forwardDistance) * ACTOR_BACK_CAMERA_DISTANCE;
  const cameraZ = homeZ + ACTOR_BACK_CAMERA_HEIGHT;
  const lookX = targetX;
  const lookY = targetY;
  const lookZ = targetZ + ACTOR_LOOK_HEIGHT;
  const lookDistance = Math.hypot(lookX - cameraX, lookY - cameraY) || 1;
  const pitch = degrees(Math.atan2(cameraZ - lookZ, lookDistance));
  const yaw = degrees(Math.atan2(lookY - cameraY, lookX - cameraX));

  return {
    position: [roundCoord(cameraX), roundCoord(cameraY), roundCoord(cameraZ)],
    angles: [roundCoord(pitch), roundCoord(yaw), 0],
    fov: ACTOR_BACK_CAMERA_FOV
  };
}

function chunkedEchoAliases(lines, aliasName, label, items, formatter) {
  const chunkNames = [];
  const chunkSize = 3;

  for (let i = 0; i < items.length; i += chunkSize) {
    const chunkIndex = Math.floor(i / chunkSize) + 1;
    const chunkName = `${aliasName}_${chunkIndex}`;
    const chunk = items.slice(i, i + chunkSize);
    chunkNames.push(chunkName);

    alias(lines, chunkName, [
      ...(i === 0 ? [echo(label)] : []),
      ...chunk.map((item) => echo(formatter(item)))
    ]);
  }

  alias(lines, aliasName, chunkNames);
}

const lines = [
  "// Generated by tools/generate-official-inferno-cfg.mjs",
  `// Source: data/inferno-banana-execute.json`,
  `// Map: ${scenario.map}`,
  "//",
  "// Run in CS2 console:",
  "//   map de_inferno",
  "//   exec cte_inferno_tactical_spike",
  "//   cte_view",
  ""
];

lines.push(echo(`${scenario.title}`));
lines.push(echo("This cfg proves the camera and staging loop on official de_inferno. It does not inject Workshop entities into the shipped map."));
lines.push("");

alias(lines, "cte_inferno_load", `map ${scenario.map}`);
alias(lines, "cte_hud_off", ["cl_drawhud 0", "r_drawviewmodel 0"]);
alias(lines, "cte_hud_on", ["cl_drawhud 1", "r_drawviewmodel 1", "fov_cs_debug 0"]);
alias(lines, "cte_exit_director", [
  "cl_drawhud 1",
  "r_drawviewmodel 1",
  "fov_cs_debug 0",
  "noclip 0",
  "jointeam 2",
  echo("Exited director camera. Normal T view restored.")
]);
alias(lines, "cte_director_help", [
  echo("Director controls: cte_review_start once, then cte_view, cte_plan_close, cte_contact, cte_plant, cte_back_views, cte_exit_director.")
]);
alias(lines, "cte_capture_mode", [
  "sv_cheats 1",
  "spec_mode 6",
  "noclip",
  "cl_drawhud 0",
  "r_drawviewmodel 0",
  echo("Free camera enabled. Frame Banana to B, then run cte_capture_camera.")
]);
alias(lines, "cte_capture_camera", [
  "sv_cheats 1",
  "getpos_exact",
  echo("Copy the printed setpos_exact and setang values into the matching specGoto entry, then rerun the generator.")
]);
alias(lines, "cte_setup", [
  "sv_cheats 1",
  "sv_lan 1",
  "mp_limitteams 0",
  "mp_autoteambalance 0",
  "mp_freezetime 0",
  "mp_roundtime 60",
  "mp_warmup_offline_enabled 1",
  "mp_warmup_pausetimer 1",
  "mp_ignore_round_win_conditions 1",
  "mp_buy_anywhere 1",
  "mp_buytime 9999",
  "mp_t_default_primary weapon_ak47",
  "mp_t_default_secondary weapon_glock",
  "mp_ct_default_primary weapon_m4a1",
  "mp_ct_default_secondary weapon_hkp2000",
  "mp_free_armor 2",
  "bot_kick",
  "bot_quota 0",
  "bot_stop 1",
  "bot_dont_shoot 1",
  "bot_zombie 1",
  "bot_allow_rifles 1",
  "bot_allow_pistols 1",
  "bot_all_weapons",
  "ammo_grenade_limit_total 6",
  "sv_grenade_trajectory_prac_pipreview 1",
  echo("Setup ready.")
]);
alias(lines, "cte_bots", [
  "sv_cheats 1",
  "bot_kick",
  "bot_stop 1",
  "bot_dont_shoot 1",
  "bot_zombie 1",
  "bot_add_t",
  "bot_add_t",
  "bot_add_t",
  "bot_add_ct",
  "bot_add_ct",
  "bot_add_ct",
  "bot_stop all",
  echo("Bots added.")
]);
alias(lines, "cte_stage_actors_1_6", [
  ...stageActorCommands(1),
  echo("Actors staged in player slots 1-6.")
]);
alias(lines, "cte_stage_actors_2_7", [
  ...stageActorCommands(2),
  echo("Actors staged in player slots 2-7.")
]);
alias(lines, "cte_stage_actors", [
  "cte_stage_actors_1_6",
  echo("Actors staged.")
]);
alias(lines, "cte_stage_actors_alt", [
  "cte_stage_actors_2_7",
  echo("Alternate actor staging applied.")
]);
alias(lines, "cte_stage", [
  "cte_setup",
  "cte_bots",
  "cte_stage_actors",
  echo("Stage ready.")
]);

alias(lines, "cte_review_start", [
  "cte_stage",
  "cte_back_support_cam",
  echo("Review scene staged once at the primary support-back camera. Now switch cameras without restaging.")
]);

for (const camera of scenario.cameraPresets) {
  alias(lines, camera.alias, directorCameraCommand(camera));
  alias(lines, `${camera.alias}_render`, renderCameraCommand(camera));
}

alias(lines, "cte_plan_close", directorCameraCommandFromSpec("Planning close", {
  position: [2350, 1825, 900],
  angles: [23, 152, 0],
  fov: 52
}));
alias(lines, "cte_plan_high", directorCameraCommandFromSpec("Planning high reference", {
  position: [2850, 1650, 2400],
  angles: [45, 152, 0],
  fov: 54
}));

const actorBackViewAliases = [];
for (const actor of scenario.actors) {
  const actorAlias = ACTOR_BACK_ALIASES.get(actor.id);
  const specGoto = actorBackCameraSpec(actor);
  if (!actorAlias || !specGoto) {
    continue;
  }

  const cameraOnlyAlias = `${actorAlias}_cam`;
  const stagedAlias = `${actorAlias}_stage`;
  actorBackViewAliases.push(actorAlias);
  alias(lines, cameraOnlyAlias, directorCameraCommandFromSpec(`${actor.label} back`, specGoto));
  alias(lines, actorAlias, [
    cameraOnlyAlias,
    echo(`${actor.label} back camera, about 2m high.`)
  ]);
  alias(lines, stagedAlias, [
    "cte_stage",
    cameraOnlyAlias,
    echo(`${actor.label} staged back camera, about 2m high.`)
  ]);
}

alias(lines, "cte_back_views", [
  echo(`Back-of-player cameras: ${actorBackViewAliases.join(", ")}.`)
]);

alias(lines, "cte_view", [
  "cte_back_support",
  echo("Primary visual target: support-back camera.")
]);

alias(lines, "cte_full_view", [
  "cte_back_support",
  echo("Primary staged view camera. Run cte_review_start first if actors are missing.")
]);

alias(lines, "cte_full_view_alt", [
  "cte_stage_actors_alt",
  "cte_back_support_cam",
  echo("Alternate actor staging applied to current review scene.")
]);

alias(lines, "cte_cam_debug", [
  "sv_cheats 1",
  echo("Camera debug BEFORE"),
  "spec_pos",
  "getpos_exact",
  "cte_plan",
  echo("Camera debug AFTER spectator-camera command"),
  "spec_pos",
  "getpos_exact",
  "cte_plan_render",
  echo("Camera debug AFTER render-camera command")
]);

chunkedEchoAliases(
  lines,
  "cte_nodes",
  "Callout-node model",
  scenario.nodes,
  (node) => `${node.label}: cover=${node.cover}, neighbors=${node.neighbors.join("/")}`
);

chunkedEchoAliases(
  lines,
  "cte_lanes",
  "Contact and utility lanes",
  scenario.lanes,
  (lane) => `${lane.id}: ${lane.from} -> ${lane.to}, type=${lane.type}${lane.blockedBy ? `, blockedBy=${lane.blockedBy}` : ""}`
);

chunkedEchoAliases(
  lines,
  "cte_actors",
  "Required staged actors",
  scenario.actors,
  (actor) => `${actor.label}: ${actor.team}, home=${actor.homeNode}${actor.targetNode ? `, target=${actor.targetNode}` : ""}`
);

chunkedEchoAliases(
  lines,
  "cte_beats",
  "Beat aliases",
  scenario.beats,
  (beat) => `${beat.alias}: ${beat.label} - ${beat.summary}`
);

for (const beat of scenario.beats) {
  const camera = cameras.get(beat.camera);
  const cameraAlias = camera?.alias || "cte_plan";
  alias(lines, beat.alias, [
    cameraAlias,
    echo(`${beat.label}: ${beat.summary}`)
  ]);
}

for (const node of scenario.nodes) {
  alias(lines, `cte_capture_${node.id}`, [
    "sv_cheats 1",
    "getpos_exact",
    echo(`Capture node ${node.label}; paste the printed position into data/inferno-banana-execute.json.`)
  ]);
}

lines.push("");
lines.push(echo("Ready. Recommended first pass: cte_view, then cte_contact or cte_plant."));

mkdirSync(dirname(outPath), { recursive: true });
writeFileSync(outPath, `${lines.join("\n")}\n`, "utf8");

console.log(`Generated ${outPath}`);
