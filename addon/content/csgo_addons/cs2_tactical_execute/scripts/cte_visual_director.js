import { Instance } from "cs_script/point_script";

const TEAM_T = 2;
const TEAM_CT = 3;

const CAMERA = {
    planning: {
        command: "spec_goto -640 -1120 860 52 38 0",
        entity: "cte_camera_director_planning",
    },
    contact: {
        command: "spec_goto -500 -760 650 50 36 0",
        entity: "cte_camera_director_contact",
    },
    plant: {
        command: "spec_goto -420 -540 610 48 42 0",
        entity: "cte_camera_director_plant",
    },
};

const ACTORS = {
    t: [
        { name: "cte_actor_entry", marker: "cte_marker_banana_entry", color: { r: 70, g: 190, b: 255, a: 255 } },
        { name: "cte_actor_support", marker: "cte_marker_car", color: { r: 70, g: 190, b: 255, a: 255 } },
        { name: "cte_actor_igl_bomb", marker: "cte_marker_logs", color: { r: 70, g: 190, b: 255, a: 255 } },
    ],
    ct: [
        { name: "cte_actor_ct_coffins", marker: "cte_marker_coffins", color: { r: 255, g: 70, b: 60, a: 255 } },
        { name: "cte_actor_ct_anchor", marker: "cte_marker_oranges", color: { r: 255, g: 70, b: 60, a: 255 } },
        { name: "cte_actor_ct_rotator", marker: "cte_marker_ct", color: { r: 255, g: 70, b: 60, a: 255 } },
    ],
};

const LABELS = [
    "cte_label_lower_banana",
    "cte_label_logs",
    "cte_label_car",
    "cte_label_sandbags",
    "cte_label_banana_entry",
    "cte_label_b_site",
    "cte_label_coffins",
    "cte_label_oranges",
    "cte_label_ct",
    "cte_label_ruins",
];

const VISUAL_GROUPS = [
    ...LABELS,
    "cte_route_banana",
    "cte_lane_coffins_banana",
    "cte_lane_ct_site",
    "cte_fx_smoke_ct",
    "cte_fx_flash_coffins",
];

let botsRequested = false;
let pendingResetTime = 0;

function fire(name, input, value = undefined, delay = 0) {
    Instance.EntFireAtName({ name, input, value, delay });
}

function setGroupEnabled(name, enabled) {
    fire(name, enabled ? "Enable" : "Disable");
    fire(name, enabled ? "ShowSprite" : "HideSprite");
}

function hideVisualHelpers() {
    for (const group of VISUAL_GROUPS) {
        setGroupEnabled(group, false);
    }
}

function markerPosition(name) {
    const marker = Instance.FindEntityByName(name);
    return marker ? marker.GetAbsOrigin() : undefined;
}

function teleportPawnToMarker(pawn, markerName) {
    const position = markerPosition(markerName);
    if (!position) {
        return false;
    }

    pawn.Teleport({ position, velocity: { x: 0, y: 0, z: 0 } });
    return true;
}

function glowActor(pawn, color) {
    if (typeof pawn.Glow === "function") {
        pawn.Glow(color);
    }
}

function nameAndPlacePawns(team, roles) {
    const pawns = Instance.GetAllPlayerControllers()
        .map((controller) => controller.GetPlayerPawn())
        .filter((pawn) => pawn && pawn.GetTeamNumber() === team);

    roles.forEach((role, index) => {
        const pawn = pawns[index];
        if (!pawn) {
            return;
        }

        pawn.SetEntityName(role.name);
        pawn.SetHealth(100);
        pawn.SetArmor(100);
        teleportPawnToMarker(pawn, role.marker);
        glowActor(pawn, role.color);
    });
}

function requestVisualBots() {
    if (botsRequested) {
        return;
    }

    botsRequested = true;
    Instance.ServerCommand("bot_quota 0");
    Instance.ServerCommand("bot_stop 1");
    Instance.ServerCommand("bot_add_t");
    Instance.ServerCommand("bot_add_t");
    Instance.ServerCommand("bot_add_t");
    Instance.ServerCommand("bot_add_ct");
    Instance.ServerCommand("bot_add_ct");
    Instance.ServerCommand("bot_add_ct");
}

function resetVisualSlice() {
    hideVisualHelpers();
    nameAndPlacePawns(TEAM_T, ACTORS.t);
    nameAndPlacePawns(TEAM_CT, ACTORS.ct);
    LABELS.forEach((label) => setGroupEnabled(label, true));
    setGroupEnabled("cte_route_banana", true);
}

function setDirectorCamera(cameraKey) {
    const camera = CAMERA[cameraKey] || CAMERA.planning;

    for (const player of Instance.GetAllPlayerControllers()) {
        if (!player || player.IsBot() || !player.IsConnected()) {
            continue;
        }

        const slot = player.GetPlayerSlot();
        Instance.ClientCommand(slot, "spec_mode 6");
        Instance.ClientCommand(slot, camera.command);
    }

    fire(camera.entity, "Enable");
}

function showPlanningFrame() {
    hideVisualHelpers();
    LABELS.forEach((label) => setGroupEnabled(label, true));
    setGroupEnabled("cte_route_banana", true);
    setDirectorCamera("planning");
}

function showContactFrame() {
    hideVisualHelpers();
    LABELS.forEach((label) => setGroupEnabled(label, true));
    setGroupEnabled("cte_lane_coffins_banana", true);
    setGroupEnabled("cte_fx_flash_coffins", true);
    setDirectorCamera("contact");
}

function showPlantFrame() {
    hideVisualHelpers();
    LABELS.forEach((label) => setGroupEnabled(label, true));
    setGroupEnabled("cte_lane_ct_site", true);
    setGroupEnabled("cte_fx_smoke_ct", true);
    setDirectorCamera("plant");
}

function configureVisualRound() {
    Instance.ServerCommand("sv_cheats 1");
    Instance.ServerCommand("mp_warmup_offline_enabled 1");
    Instance.ServerCommand("mp_warmup_pausetimer 1");
    Instance.ServerCommand("mp_freezetime 0");
    Instance.ServerCommand("mp_roundtime 60");
    Instance.ServerCommand("mp_limitteams 0");
    Instance.ServerCommand("mp_autoteambalance 0");
    Instance.ServerCommand("mp_restartgame 1");
}

Instance.OnActivate(() => {
    configureVisualRound();
    requestVisualBots();
    pendingResetTime = Instance.GetGameTime() + 2.0;
    Instance.SetNextThink(Instance.GetGameTime() + 0.25);
});

Instance.OnRoundStart(() => {
    requestVisualBots();
    pendingResetTime = Instance.GetGameTime() + 1.0;
    Instance.SetNextThink(Instance.GetGameTime() + 0.25);
});

Instance.OnPlayerActivate(({ player }) => {
    if (!player.IsBot()) {
        player.JoinTeam(1);
    }

    pendingResetTime = Instance.GetGameTime() + 1.0;
    Instance.SetNextThink(Instance.GetGameTime() + 0.25);
});

Instance.SetThink(() => {
    if (pendingResetTime > 0 && Instance.GetGameTime() >= pendingResetTime) {
        pendingResetTime = 0;
        resetVisualSlice();
        showPlanningFrame();
    }

    Instance.SetNextThink(Instance.GetGameTime() + 0.25);
});

Instance.OnScriptInput("visual_reset", () => resetVisualSlice());
Instance.OnScriptInput("show_planning_frame", () => showPlanningFrame());
Instance.OnScriptInput("show_contact_frame", () => showContactFrame());
Instance.OnScriptInput("show_plant_frame", () => showPlantFrame());
Instance.OnScriptInput("hide_visual_overlays", () => hideVisualHelpers());

Instance.RegisterCheatCommand("cte_visual_reset", () => resetVisualSlice());
Instance.RegisterCheatCommand("cte_plan_view", () => showPlanningFrame());
Instance.RegisterCheatCommand("cte_contact_view", () => showContactFrame());
Instance.RegisterCheatCommand("cte_plant_view", () => showPlantFrame());
