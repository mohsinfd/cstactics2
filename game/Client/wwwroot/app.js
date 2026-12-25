const elements = {
  board: document.querySelector("#board"),
  boardOverlay: document.querySelector("#boardOverlay"),
  beatOverlay: document.querySelector("#beatOverlay"),
  phasePill: document.querySelector("#phasePill"),
  unitList: document.querySelector("#unitList"),
  eventList: document.querySelector("#eventList"),
  actions: document.querySelector("#actions"),
  bombState: document.querySelector("#bombState"),
  contactTitle: document.querySelector("#contactTitle"),
  contactCopy: document.querySelector("#contactCopy"),
  contactPanel: document.querySelector(".contactPanel"),
  contactChoices: document.querySelector("#contactChoices"),
  runExecuteBtn: document.querySelector("#runExecuteBtn"),
  commitBtn: document.querySelector("#commitBtn"),
  recommendedBtn: document.querySelector("#recommendedBtn"),
  clearPlanBtn: document.querySelector("#clearPlanBtn"),
  retryBtn: document.querySelector("#retryBtn"),
  planQueueList: document.querySelector("#planQueueList"),
  queueStatus: document.querySelector("#queueStatus"),
  startBtn: document.querySelector("#startBtn"),
  introRecommendedBtn: document.querySelector("#introRecommendedBtn"),
  introRetryBtn: document.querySelector("#introRetryBtn"),
  intro: document.querySelector("#intro"),
  debrief: document.querySelector("#debrief"),
  debriefTitle: document.querySelector("#debriefTitle"),
  debriefLines: document.querySelector("#debriefLines"),
  debriefRetryBtn: document.querySelector("#debriefRetryBtn")
};

const NODE_POINTS = {
  lower_banana: { x: 13, y: 58 },
  logs: { x: 27, y: 57 },
  car: { x: 39, y: 52 },
  sandbags: { x: 45, y: 43 },
  banana_entry: { x: 52, y: 51 },
  b_site: { x: 63, y: 55 },
  coffins: { x: 66, y: 34 },
  oranges: { x: 74, y: 56 },
  ct: { x: 84, y: 49 },
  ruins: { x: 91, y: 39 },
  ct_smoke: { x: 82, y: 49 }
};

const ACTION_HINTS = {
  smoke: "Cuts the CT lane before the hit.",
  flash: "Suppresses a holder on that position.",
  move: "Commits timing through the shown path.",
  hold: "Keeps support ready on this callout.",
  fall_back: "Leaves the fight and gives up pressure.",
  trade: "Takes the immediate fight after contact.",
  shoot: "Clears the visible defender.",
  plant: "Crosses into the site and starts the plant.",
  continue: "Keeps the execute moving without spending the trade."
};

const ACTION_OUTCOMES = {
  "Smoke CT": "Rotator sightline blocked",
  "Flash Coffins": "Coffins reaction weakened",
  "Swing Banana": "Likely contact: Coffins",
  "Hold Logs": "Support watches the lane",
  "Trade Coffins": "Answer first contact",
  "Clear Oranges": "Remove site hold",
  "Flash Oranges": "Site player loses reaction",
  "Fall Back Car": "Give up plant pressure",
  "Continue": "Accept the next timing window",
  "Plant B": "Bomb pressure online"
};

let scenario = null;
let state = null;
let lastEvents = [];
let previewAction = null;
let selectedAction = null;
let visualUnits = [];
let visualPhase = null;
let isPlaying = false;
let isAutoExecuting = false;
let beatOverride = null;
let highlightedUnits = new Set();
let planQueue = [];
let activePlanIndex = -1;
let activeContactEvent = null;
let audioContext = null;
const PLAYTEST_LOG_KEY = "tactica2.playtestLog";
window.__TACTICA2_PLAYTEST_LOG__ = [];
const playtestLog = window.__TACTICA2_PLAYTEST_LOG__;

window.__TACTICA2_GET_PLAYTEST_LOG__ = () => playtestLog.map(item => ({ ...item }));
try {
  window.localStorage.setItem(PLAYTEST_LOG_KEY, "[]");
} catch {
}

async function init() {
  scenario = await api("/api/scenario");
  render();
}

async function startSession(queuePlan = false) {
  state = await api("/api/session", { method: "POST" });
  lastEvents = [];
  previewAction = null;
  selectedAction = null;
  visualUnits = cloneUnits(state.units);
  visualPhase = null;
  isPlaying = false;
  isAutoExecuting = false;
  beatOverride = null;
  highlightedUnits = new Set();
  planQueue = [];
  activePlanIndex = -1;
  activeContactEvent = null;
  elements.intro.hidden = true;
  logPlaytest("scenario_started", { scenario: scenario.scenario });
  if (queuePlan) {
    await queueRecommendedPlan("intro");
    return;
  }
  render();
}

async function retry() {
  logPlaytest("retry_clicked", { phase: state?.phase ?? "Intro" });
  if (!state?.sessionId) {
    await startSession(false);
    return;
  }

  state = await api(`/api/session/${state.sessionId}/retry`, { method: "POST" });
  lastEvents = [];
  previewAction = null;
  selectedAction = null;
  visualUnits = cloneUnits(state.units);
  visualPhase = null;
  isPlaying = false;
  isAutoExecuting = false;
  beatOverride = null;
  highlightedUnits = new Set();
  planQueue = [];
  activePlanIndex = -1;
  activeContactEvent = null;
  elements.debrief.hidden = true;
  elements.intro.hidden = true;
  logPlaytest("scenario_started", { scenario: scenario.scenario, retry: true });
  render();
}

async function applyAction(key, source = "manual") {
  if (isPlaying || !state) {
    playDenySound();
    return;
  }

  const action = state.actions.find(item => item.key === key);
  if (!action) {
    playDenySound();
    return;
  }

  logCommittedAction(action, source);
  const beforeUnits = cloneUnits(currentUnits());
  const nextState = await api(`/api/session/${state.sessionId}/action`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ key })
  });
  await playTurn(beforeUnits, nextState);
}

async function queueRecommendedPlan(source = "hud") {
  if (isPlaying || isAutoExecuting) {
    return;
  }

  if (!state) {
    await startSession(false);
  }

  planQueue = recommendedPlanSteps();
  activePlanIndex = -1;
  previewAction = null;
  selectedAction = null;
  logPlaytest("recommended_plan_clicked", { source, steps: planQueue.map(step => step.label) });
  render();
}

async function runExecute() {
  if (isPlaying || isAutoExecuting || !state || state.phase === "Debrief") {
    return;
  }

  if (planQueue.length === 0) {
    await queueRecommendedPlan("run_execute");
  }

  isAutoExecuting = true;
  selectedAction = null;
  previewAction = null;

  for (let index = 0; index < planQueue.length; index += 1) {
    if (state.phase === "Debrief") {
      break;
    }

    const step = planQueue[index];
    if (step.status === "done") {
      continue;
    }

    activePlanIndex = index;
    step.status = "running";
    render();

    const action = findQueuedAction(step);
    if (!action) {
      step.status = "blocked";
      logPlaytest("plan_step_blocked", { label: step.label, phase: state.phase });
      break;
    }

    await applyAction(action.key, "plan_queue");
    step.status = "done";
    render();
  }

  activePlanIndex = -1;
  isAutoExecuting = false;
  render();
}

function clearPlanQueue() {
  if (isPlaying || isAutoExecuting) {
    return;
  }

  planQueue = [];
  activePlanIndex = -1;
  selectedAction = null;
  previewAction = null;
  render();
}

async function api(url, options) {
  const response = await fetch(url, options);
  if (!response.ok) {
    const text = await response.text();
    throw new Error(text || response.statusText);
  }
  return response.json();
}

function render() {
  if (!scenario) {
    return;
  }

  renderBoard();
  renderBeatOverlay();
  renderHud();
  renderPlanQueue();
  renderActions();
  renderDebrief();
}

function renderBoard() {
  const units = currentUnits();
  const contact = currentContactEvent();

  elements.board.classList.toggle("freeze", Boolean(contact) && state?.phase === "ContactDecision");
  elements.board.classList.toggle("resolving", isPlaying);
  elements.boardOverlay.innerHTML = "";

  const overlay = svg("svg", "overlaySvg");
  elements.boardOverlay.appendChild(overlay);

  renderPreview(overlay, units);
  renderContactLane(overlay, units, contact);
  renderUnits(units, contact);
}

function renderPreview(overlay, units) {
  const activePreview = previewAction ?? selectedAction ?? suggestedPreviewAction();
  if (!activePreview || !state) {
    return;
  }

  const actor = units.find(unit => unit.id === activePreview.unit);
  const targetPoint = pointFor(activePreview.target);
  const actorPoint = actor ? pointFor(actor.position) : null;
  if (!targetPoint) {
    return;
  }

  if (activePreview.action === "move" || activePreview.action === "fall_back") {
    const path = actor ? findPath(actor.position, activePreview.target) : [];
    const points = path.map(pointFor).filter(Boolean);
    if (actorPoint && points.length > 0) {
      overlay.appendChild(polyline([actorPoint, ...points], "pathLine"));
    }
    elements.boardOverlay.appendChild(marker("previewGhost", targetPoint));
    return;
  }

  if (activePreview.action === "smoke" || activePreview.action === "flash") {
    overlay.appendChild(circle(targetPoint, 7, "utilityRing"));
    return;
  }

  if (activePreview.action === "trade" || activePreview.action === "shoot") {
    const target = units.find(unit => unit.id === activePreview.target);
    const defenderPoint = target ? pointFor(target.position) : targetPoint;
    if (actorPoint && defenderPoint) {
      overlay.appendChild(svgLine(actorPoint, defenderPoint, "laneLine"));
      elements.boardOverlay.appendChild(marker("targetPulse", defenderPoint));
    }
    return;
  }

  if (activePreview.action === "plant") {
    overlay.appendChild(circle(targetPoint, 7.5, "utilityRing"));
  }
}

function renderContactLane(overlay, units, contact) {
  if (!contact) {
    return;
  }

  const actor = units.find(unit => unit.id === contact.actor);
  const target = units.find(unit => unit.id === contact.target);
  if (!actor || !target) {
    return;
  }

  const actorPoint = pointFor(actor.position);
  const targetPoint = pointFor(target.position);
  if (!actorPoint || !targetPoint) {
    return;
  }

  overlay.appendChild(svgLine(actorPoint, targetPoint, "laneLine"));
  elements.boardOverlay.appendChild(marker("targetPulse", targetPoint));
}

function renderBeatOverlay() {
  const beat = currentBeat();
  if (!beat) {
    elements.beatOverlay.hidden = true;
    elements.beatOverlay.innerHTML = "";
    elements.beatOverlay.classList.remove("premiumContact");
    return;
  }

  elements.beatOverlay.hidden = false;
  elements.beatOverlay.classList.toggle("premiumContact", Boolean(beat.contact));
  elements.beatOverlay.innerHTML = `<strong>${beat.title}</strong><span>${beat.copy}</span>${beat.cta ? `<em class="beatCta">${beat.cta}</em>` : ""}`;
}

function renderUnits(units, contact) {
  const existing = elements.board.querySelectorAll(".unit");
  existing.forEach(item => item.remove());
  const roles = contactRoles(contact);

  const byPosition = new Map();
  for (const unit of units) {
    const base = pointFor(unit.position);
    if (!base) {
      continue;
    }

    const count = byPosition.get(unit.position) ?? 0;
    byPosition.set(unit.position, count + 1);
    const offset = offsetFor(count);
    const figure = document.createElement("div");
    const involved = contact && (contact.actor === unit.id || contact.target === unit.id);
    const highlighted = highlightedUnits.has(unit.id);
    const shooter = roles.shooter === unit.id;
    const victim = roles.victim === unit.id;
    const trader = roles.trader === unit.id;
    figure.className = `unit ${unit.team} ${unit.alive ? "" : "down"} ${involved ? "involved" : ""} ${highlighted ? "highlighted" : ""} ${shooter ? "contactShooter" : ""} ${victim ? "contactVictim" : ""} ${trader ? "contactTrader" : ""}`;
    place(figure, { x: base.x + offset.x, y: base.y + offset.y });

    const body = document.createElement("div");
    body.className = "unitBody";
    figure.appendChild(body);

    const label = document.createElement("span");
    label.className = "unitLabel";
    label.textContent = shortUnitLabel(unit.id);
    figure.appendChild(label);

    elements.board.appendChild(figure);
  }
}

function renderHud() {
  const phase = visualPhase ?? state?.phase ?? "Planning";
  elements.phasePill.textContent = phaseLabel(phase);
  elements.phasePill.classList.toggle("contact", phase === "ContactDecision");
  elements.phasePill.classList.toggle("debrief", phase === "Debrief");
  elements.bombState.textContent = state?.bombPlanted ? `Bomb planted at ${labelNode(state.bombSite)}` : "Bomb not planted";

  renderUnitList();
  renderContactPanel();
  renderEventList();
}

function renderUnitList() {
  elements.unitList.innerHTML = "";
  for (const unit of currentUnits().sort((a, b) => `${a.team}${a.id}`.localeCompare(`${b.team}${b.id}`))) {
    const row = document.createElement("div");
    row.className = "unitRow";
    row.innerHTML = `<strong>${unit.team} ${shortUnitLabel(unit.id)}</strong><span>${labelNode(unit.position)} / ${unit.alive ? "alive" : "down"}</span>`;
    elements.unitList.appendChild(row);
  }
}

function renderContactPanel() {
  const contact = currentContactEvent();
  const legalContactActions = (state?.actions ?? []).filter(action => contactActionVisible(action, contact));

  elements.contactPanel.classList.toggle("active", Boolean(contact) || state?.phase === "ContactDecision");
  elements.contactTitle.textContent = contact ? `${shortUnitLabel(contact.actor)} / ${shortUnitLabel(contact.target)}` : "No contact";
  elements.contactCopy.textContent = contact ? eventText(contact) : "Run the timing and watch the held lanes.";

  elements.contactChoices.innerHTML = "";
  if (state?.phase === "ContactDecision") {
    for (const action of legalContactActions) {
      const item = document.createElement("button");
      item.className = "choicePill";
      item.type = "button";
      item.textContent = contactChoiceLabel(action);
      item.addEventListener("click", () => selectAction(action));
      elements.contactChoices.appendChild(item);
    }
  }
}

function renderEventList() {
  elements.eventList.innerHTML = "";
  const events = lastEvents.filter(event => event.kind !== "PhaseChanged").slice(-5);
  if (events.length === 0) {
    const row = document.createElement("div");
    row.className = "eventRow";
    row.textContent = "Ready.";
    elements.eventList.appendChild(row);
    return;
  }

  for (const event of events) {
    const row = document.createElement("div");
    row.className = `eventRow ${isImpactEvent(event) ? "impact" : ""}`;
    row.textContent = eventText(event);
    elements.eventList.appendChild(row);
  }
}

function renderPlanQueue() {
  elements.planQueueList.innerHTML = "";
  elements.queueStatus.textContent = queueStatusText();

  for (let index = 0; index < planQueue.length; index += 1) {
    const step = planQueue[index];
    const item = document.createElement("li");
    const status = index === activePlanIndex && step.status === "queued" ? "running" : step.status;
    item.className = `queueStep ${status}`;
    item.innerHTML = `<strong>${step.label}</strong><span>${queueStepStatus(step, index)}</span>`;
    elements.planQueueList.appendChild(item);
  }
}

function renderActions() {
  elements.actions.innerHTML = "";
  elements.runExecuteBtn.disabled = isPlaying || isAutoExecuting || !state || state.phase === "Debrief" || planQueue.length === 0;
  elements.commitBtn.disabled = isPlaying || isAutoExecuting || !selectedAction || !state || state.phase === "Debrief";
  elements.recommendedBtn.disabled = isPlaying || isAutoExecuting || !state || state.phase === "Debrief";
  elements.clearPlanBtn.disabled = isPlaying || isAutoExecuting || planQueue.length === 0;
  elements.retryBtn.disabled = isPlaying || isAutoExecuting || !state;

  if (!state) {
    return;
  }

  if (isPlaying) {
    elements.commitBtn.disabled = true;
    const status = document.createElement("div");
    status.className = "resolvingStatus";
    status.textContent = "Resolving timing...";
    elements.actions.appendChild(status);
    return;
  }

  if (state.phase === "Debrief") {
    return;
  }

  for (const action of visibleDeckActions()) {
    const button = document.createElement("button");
    const selected = selectedAction?.key === action.key;
    button.className = `actionButton ${actionClass(action.action)} ${selected ? "selected" : ""}`;
    button.type = "button";
    button.disabled = isAutoExecuting;
    button.innerHTML = `${action.label}<small>${shortUnitLabel(action.unit)} -> ${labelTarget(action.target)}</small><span>${ACTION_OUTCOMES[action.label] ?? ACTION_HINTS[action.action] ?? "Commit the call."}</span>`;
    button.addEventListener("mouseenter", () => setPreview(action));
    button.addEventListener("mouseleave", clearPreview);
    button.addEventListener("focus", () => setPreview(action));
    button.addEventListener("blur", clearPreview);
    button.addEventListener("click", () => selectAction(action));
    elements.actions.appendChild(button);
  }
}

function visibleDeckActions() {
  const actions = state?.actions ?? [];
  if (state?.phase !== "ContactDecision") {
    return actions;
  }

  const contact = currentContactEvent();
  return actions.filter(action => contactActionVisible(action, contact));
}

function contactActionVisible(action, contact) {
  if (!["trade", "shoot", "flash", "fall_back", "plant", "continue"].includes(action.action)) {
    return false;
  }

  if ((action.action === "trade" || action.action === "shoot") && contact?.target) {
    return sameText(action.target, contact.target);
  }

  return true;
}

function renderDebrief() {
  if (isPlaying || !state?.debrief) {
    elements.debrief.hidden = true;
    return;
  }

  elements.debrief.hidden = false;
  elements.debriefTitle.textContent = state.debrief.won ? "Execute complete" : "Execute failed";
  elements.debriefLines.innerHTML = "";
  for (const line of state.debrief.lines) {
    const item = document.createElement("li");
    item.textContent = line;
    elements.debriefLines.appendChild(item);
  }
}

async function playTurn(beforeUnits, nextState) {
  const events = nextState.recentEvents ?? [];
  state = nextState;
  lastEvents = [];
  previewAction = null;
  selectedAction = null;
  visualUnits = cloneUnits(beforeUnits);
  visualPhase = "Executing";
  isPlaying = true;
  beatOverride = { title: "Timing running", copy: "Executing the call." };
  highlightedUnits = new Set();
  render();

  for (const event of events) {
    applyVisualEvent(event);
    rememberContactEvent(event);
    trackSimEvent(event);
    lastEvents = [...lastEvents, event].slice(-6);
    beatOverride = beatForEvent(event);
    visualPhase = event.kind === "PhaseChanged" ? event.target : visualPhase;
    render();
    await delay(eventDelay(event));
  }

  visualUnits = cloneUnits(nextState.units);
  visualPhase = null;
  beatOverride = null;
  highlightedUnits = new Set();
  lastEvents = events;
  isPlaying = false;
  if (nextState.phase !== "ContactDecision") {
    activeContactEvent = null;
  }
  render();
}

function applyVisualEvent(event) {
  highlightedUnits = new Set([event.actor, event.target].filter(Boolean));

  if (event.kind === "CalloutReached") {
    updateVisualUnit(event.actor, unit => {
      unit.position = event.node;
    });
  }

  if (event.kind === "UnitDowned") {
    updateVisualUnit(event.actor, unit => {
      unit.alive = false;
    });
  }

  if (event.kind === "BombPlanted") {
    updateVisualUnit(event.actor, unit => {
      unit.position = event.target;
    });
  }
}

function trackSimEvent(event) {
  playEventSound(event);

  if (event.kind === "ContactTriggered") {
    logPlaytest("contact_triggered", {
      actor: event.actor,
      target: event.target,
      node: event.node
    });
  }

  if (event.kind === "RoundEnded") {
    logPlaytest("round_ended", {
      winner: event.target,
      bombPlanted: state?.bombPlanted ?? false
    });
  }
}

function logCommittedAction(action, source) {
  if (!action) {
    return;
  }

  logPlaytest("action_committed", {
    source,
    label: action.label,
    unit: action.unit,
    action: action.action,
    target: action.target,
    phase: state?.phase
  });

  if (action.action === "trade" || action.action === "shoot") {
    logPlaytest("trade_taken", {
      label: action.label,
      unit: action.unit,
      target: action.target
    });
  }

  if (action.action === "plant") {
    logPlaytest("plant_attempted", {
      label: action.label,
      unit: action.unit,
      target: action.target
    });
  }
}

function logPlaytest(name, details = {}) {
  playtestLog.push({
    name,
    at: new Date().toISOString(),
    sessionId: state?.sessionId ?? null,
    ...details
  });

  document.documentElement.dataset.playtestLogCount = String(playtestLog.length);
  try {
    window.localStorage.setItem(PLAYTEST_LOG_KEY, JSON.stringify(playtestLog));
  } catch {
  }
}

function playEventSound(event) {
  switch (event.kind) {
    case "SmokeBlooms":
      playTone(115, 0.11, "sine", 0.06);
      break;
    case "FlashPops":
      playTone(520, 0.07, "triangle", 0.08);
      break;
    case "ContactTriggered":
      playTone(180, 0.13, "square", 0.12, 90);
      break;
    case "ReactionShotFired":
    case "TradeShotFired":
      playTone(82, 0.055, "sawtooth", 0.16);
      break;
    case "ShotHit":
    case "UnitDowned":
      playTone(58, 0.09, "triangle", 0.13);
      break;
    case "BombPlanted":
      playTone(260, 0.16, "sine", 0.09, 190);
      break;
    case "RoundEnded":
      playTone(event.target === "T" ? 420 : 130, 0.22, "triangle", 0.1, event.target === "T" ? 620 : 88);
      break;
    default:
      break;
  }
}

function playConfirmSound() {
  playTone(360, 0.045, "sine", 0.05, 440);
}

function playDenySound() {
  playTone(120, 0.07, "square", 0.04, 96);
}

function playTone(frequency, duration, type = "sine", peak = 0.08, endFrequency = null) {
  try {
    const AudioType = window.AudioContext || window.webkitAudioContext;
    if (!AudioType) {
      return;
    }

    audioContext ??= new AudioType();
    const now = audioContext.currentTime;
    const oscillator = audioContext.createOscillator();
    const gain = audioContext.createGain();
    oscillator.type = type;
    oscillator.frequency.setValueAtTime(frequency, now);
    if (endFrequency) {
      oscillator.frequency.exponentialRampToValueAtTime(endFrequency, now + duration);
    }
    gain.gain.setValueAtTime(0.0001, now);
    gain.gain.exponentialRampToValueAtTime(peak, now + 0.01);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + duration);
    oscillator.connect(gain);
    gain.connect(audioContext.destination);
    oscillator.start(now);
    oscillator.stop(now + duration + 0.01);
  } catch {
  }
}

function updateVisualUnit(id, update) {
  visualUnits = visualUnits.map(unit => {
    if (unit.id !== id) {
      return unit;
    }

    const next = { ...unit };
    update(next);
    return next;
  });
}

function beatForEvent(event) {
  if (event.kind === "PhaseChanged") {
    return {
      title: phaseLabel(event.target),
      copy: event.message
    };
  }

  if (event.kind === "ContactTriggered" || event.kind === "ReactionShotFired") {
    return {
      title: "CONTACT",
      copy: eventText(event),
      cta: "Trade Window",
      contact: true
    };
  }

  if (event.kind === "TradeAvailable") {
    return {
      title: "TRADE WINDOW",
      copy: eventText(event),
      cta: "Trade Shot",
      contact: true
    };
  }

  return {
    title: beatTitle(event.kind),
    copy: eventText(event)
  };
}

function eventDelay(event) {
  switch (event.kind) {
    case "PhaseChanged":
      return 180;
    case "CalloutReached":
      return 260;
    case "ContactTriggered":
    case "TradeAvailable":
      return 650;
    case "ReactionShotFired":
    case "TradeShotFired":
      return 420;
    case "ShotHit":
    case "UnitDowned":
      return 520;
    case "BombPlanted":
    case "RoundEnded":
      return 650;
    default:
      return 360;
  }
}

function delay(ms) {
  return new Promise(resolve => window.setTimeout(resolve, ms));
}

function cloneUnits(units) {
  return (units ?? []).map(unit => ({ ...unit }));
}

function suggestedPreviewAction() {
  if (isPlaying || isAutoExecuting || !state || previewAction || selectedAction || state.phase === "Debrief") {
    return null;
  }

  if (state.phase === "ContactDecision") {
    const actions = visibleDeckActions();
    return actions.find(action => ["trade", "shoot", "plant"].includes(action.action)) ?? actions[0] ?? null;
  }

  return state.actions[0] ?? null;
}

function recommendedPlanSteps() {
  const steps = (scenario?.recommendedPlan ?? []).map(order => ({
    label: order.label || order.action,
    unit: order.unit,
    action: order.action,
    target: order.target,
    status: "queued"
  }));

  if (steps.length > 0) {
    return steps;
  }

  return ["Smoke CT", "Flash Coffins", "Swing Banana", "Trade Coffins", "Clear Oranges", "Plant B"]
    .map(label => ({ label, status: "queued" }));
}

function findQueuedAction(step) {
  const actions = state?.actions ?? [];
  const byLabel = actions.find(action => sameText(action.label, step.label));
  if (byLabel) {
    return byLabel;
  }

  return actions.find(action =>
    sameText(action.unit, step.unit)
    && sameText(action.action, step.action)
    && sameText(action.target, step.target));
}

function queueStatusText() {
  if (planQueue.length === 0) {
    return "No orders queued";
  }

  const done = planQueue.filter(step => step.status === "done").length;
  const blocked = planQueue.some(step => step.status === "blocked");
  if (blocked) {
    return `${done}/${planQueue.length} resolved`;
  }

  if (isAutoExecuting) {
    return `${done}/${planQueue.length} running`;
  }

  return `${done}/${planQueue.length} ready`;
}

function queueStepStatus(step, index) {
  if (step.status === "done") {
    return "resolved";
  }

  if (step.status === "blocked") {
    return "blocked";
  }

  if (index === activePlanIndex || step.status === "running") {
    return "running";
  }

  return "queued";
}

function currentBeat() {
  if (beatOverride) {
    return beatOverride;
  }

  const inspectedAction = previewAction ?? selectedAction;
  if (inspectedAction) {
    return {
      title: inspectedAction.label,
      copy: `${ACTION_HINTS[inspectedAction.action] ?? "Commit the call."} ${ACTION_OUTCOMES[inspectedAction.label] ?? ""}`.trim()
    };
  }

  if (!state) {
    return {
      title: "Plan the hit",
      copy: "Smoke CT, swing Banana, trade the first contact, then plant B."
    };
  }

  const important = [...lastEvents].reverse().find(event => event.kind !== "PhaseChanged");
  if (state.phase === "ContactDecision") {
    const trade = state.actions.find(action => action.action === "trade" || action.action === "shoot");
    return {
      title: "CONTACT",
      copy: trade && important ? `${eventText(important)} ${trade.label} is available.` : "Choose whether to trade, use utility, plant, or fall back.",
      cta: trade?.label ?? "Resolve Contact",
      contact: true
    };
  }

  if (state.phase === "Debrief") {
    return null;
  }

  if (important) {
    return {
      title: beatTitle(important.kind),
      copy: eventText(important)
    };
  }

  return {
    title: "Plan Beat",
    copy: "Call the opening utility or commit the entry timing."
  };
}

function beatTitle(kind) {
  switch (kind) {
    case "SmokeBlooms":
      return "Lane cut";
    case "FlashPops":
    case "UnitSuppressed":
      return "Utility lands";
    case "TimingStarted":
    case "CalloutReached":
      return "Timing running";
    case "ContactTriggered":
    case "ReactionShotFired":
      return "Contact";
    case "TradeShotFired":
    case "ShotHit":
      return "Fight resolved";
    case "ContactContinued":
      return "Timing continues";
    case "BombPlanted":
      return "Bomb planted";
    default:
      return "Execute";
  }
}

function setPreview(action) {
  if (isPlaying || isAutoExecuting) {
    return;
  }

  previewAction = action;
  render();
}

function clearPreview() {
  previewAction = null;
  render();
}

function selectAction(action) {
  if (isPlaying || isAutoExecuting) {
    return;
  }

  selectedAction = action;
  previewAction = null;
  render();
}

function currentUnits() {
  if (visualUnits.length > 0) {
    return visualUnits;
  }

  return state?.units ?? scenario.units.map(unit => ({
    id: unit.id,
    team: unit.team,
    position: unit.spawn,
    alive: true
  }));
}

function currentContactEvent() {
  return [...lastEvents].reverse().find(event => event.kind === "TradeAvailable" || event.kind === "ContactTriggered") ?? activeContactEvent;
}

function rememberContactEvent(event) {
  if (event.kind === "TradeAvailable" || event.kind === "ContactTriggered") {
    activeContactEvent = event;
  }
}

function contactRoles(event) {
  if (!event) {
    return {};
  }

  if (event.kind === "ContactTriggered") {
    return { shooter: event.target, victim: event.actor };
  }

  if (event.kind === "TradeAvailable") {
    return { shooter: event.target, trader: event.actor };
  }

  if (event.kind === "ReactionShotFired" || event.kind === "TradeShotFired" || event.kind === "ShotHit") {
    return { shooter: event.actor, victim: event.target };
  }

  if (event.kind === "UnitDowned") {
    return { victim: event.actor };
  }

  return {};
}

function isImpactEvent(event) {
  return ["ContactTriggered", "ReactionShotFired", "ShotHit", "UnitDowned", "TradeAvailable"].includes(event.kind);
}

function actionClass(action) {
  if (action === "trade" || action === "shoot" || action === "fall_back" || action === "continue") {
    return "contactAction";
  }
  if (action === "smoke" || action === "flash") {
    return "utilityAction";
  }
  if (action === "plant") {
    return "plantAction";
  }
  return "";
}

function contactChoiceLabel(action) {
  switch (action.action) {
    case "trade":
      return "Take Trade";
    case "shoot":
      return action.label;
    case "fall_back":
      return action.label;
    case "flash":
      return action.label;
    case "plant":
      return "Continue to Plant";
    case "continue":
      return "Continue";
    default:
      return action.label;
  }
}

function phaseLabel(phase) {
  if (phase === "Planning") {
    return "Plan Beat";
  }

  if (phase === "Executing") {
    return "Resolve Beat";
  }

  return phase === "ContactDecision" ? "Contact Freeze" : phase;
}

function findPath(from, to) {
  if (from === to) {
    return [];
  }

  const edges = scenario.board.edges;
  const neighbors = new Map();
  for (const node of scenario.board.nodes) {
    neighbors.set(node.id, []);
  }

  for (const edge of edges) {
    neighbors.get(edge.from)?.push(edge.to);
    if (!edge.oneWay) {
      neighbors.get(edge.to)?.push(edge.from);
    }
  }

  const queue = [from];
  const previous = new Map([[from, null]]);
  while (queue.length > 0) {
    const current = queue.shift();
    if (current === to) {
      break;
    }
    for (const next of neighbors.get(current) ?? []) {
      if (previous.has(next)) {
        continue;
      }
      previous.set(next, current);
      queue.push(next);
    }
  }

  if (!previous.has(to)) {
    return [];
  }

  const path = [];
  let cursor = to;
  while (cursor !== from) {
    path.push(cursor);
    cursor = previous.get(cursor);
  }
  path.reverse();
  return path;
}

function pointFor(id) {
  return NODE_POINTS[id] ?? null;
}

function place(element, point) {
  element.style.left = `${point.x}%`;
  element.style.top = `${point.y}%`;
}

function marker(className, point) {
  const item = document.createElement("div");
  item.className = className;
  place(item, point);
  return item;
}

function offsetFor(index) {
  const offsets = [
    { x: -1.9, y: -4.6 },
    { x: 2.1, y: -4.1 },
    { x: -2.0, y: 4.4 },
    { x: 2.2, y: 4.6 }
  ];
  return offsets[index % offsets.length];
}

function shortUnitLabel(id) {
  const labels = {
    t_entry: "Entry",
    t_support: "Support",
    t_igl: "IGL",
    ct_coffins: "Coffins Hold",
    ct_oranges: "Site Anchor",
    ct_rotator: "Rotator"
  };
  return labels[id] ?? id.replaceAll("_", " ");
}

function labelNode(id) {
  if (!id) {
    return "";
  }
  const labels = {
    lower_banana: "Lower Banana",
    logs: "Logs",
    car: "Car",
    sandbags: "Sandbags",
    banana_entry: "Banana Entry",
    b_site: "B Site",
    coffins: "Coffins",
    oranges: "Oranges",
    ct: "CT",
    ruins: "Ruins",
    ct_smoke: "CT Smoke"
  };
  return labels[id] ?? id.replaceAll("_", " ");
}

function labelTarget(id) {
  if (scenario.units.some(unit => unit.id === id)) {
    return shortUnitLabel(id);
  }
  return labelNode(id);
}

function startedOrderLabel(event) {
  const match = String(event.message ?? "").match(/starts (.+)\.$/i);
  return match?.[1] ?? labelTarget(event.target);
}

function sameText(left, right) {
  return String(left ?? "").toLowerCase() === String(right ?? "").toLowerCase();
}

function eventText(event) {
  switch (event.kind) {
    case "SmokeBlooms":
      return `${shortUnitLabel(event.actor)} smokes ${labelNode(event.target)}.`;
    case "FlashPops":
      return `${shortUnitLabel(event.actor)} flashes ${labelNode(event.target)}.`;
    case "UnitSuppressed":
      return `${shortUnitLabel(event.target)} is flashed off ${labelNode(event.node)}.`;
    case "TimingStarted":
      return `${shortUnitLabel(event.actor)} starts ${startedOrderLabel(event)}.`;
    case "CalloutReached":
      return `${shortUnitLabel(event.actor)} reaches ${labelNode(event.node)}.`;
    case "ContactTriggered":
      return `${shortUnitLabel(event.actor)} crosses the lane held by ${shortUnitLabel(event.target)}.`;
    case "ReactionShotFired":
      return `${shortUnitLabel(event.actor)} reacts on ${shortUnitLabel(event.target)}.`;
    case "ShotHit":
      return `${shortUnitLabel(event.actor)} hits ${shortUnitLabel(event.target)}.`;
    case "UnitDowned":
      return `${shortUnitLabel(event.actor)} is down.`;
    case "TradeAvailable":
      return `${shortUnitLabel(event.actor)} can trade ${shortUnitLabel(event.target)}.`;
    case "TradeShotFired":
      return `${shortUnitLabel(event.actor)} fires on ${shortUnitLabel(event.target)}.`;
    case "BombPlanted":
      return `${shortUnitLabel(event.actor)} plants at ${labelNode(event.target)}.`;
    case "RoundEnded":
      return event.target === "T" ? "T side wins the round." : "CT side holds the site.";
    case "ContactContinued":
      return `${shortUnitLabel(event.actor)} keeps the hit moving.`;
    case "PhaseChanged":
      return event.message;
    default:
      return event.message;
  }
}

function svg(name, className) {
  const element = document.createElementNS("http://www.w3.org/2000/svg", name);
  element.setAttribute("class", className);
  if (className === "overlaySvg") {
    element.setAttribute("viewBox", "0 0 100 100");
    element.setAttribute("preserveAspectRatio", "none");
  }
  return element;
}

function svgLine(from, to, className) {
  const line = svg("line", className);
  line.setAttribute("x1", from.x);
  line.setAttribute("y1", from.y);
  line.setAttribute("x2", to.x);
  line.setAttribute("y2", to.y);
  return line;
}

function polyline(points, className) {
  const line = svg("polyline", className);
  line.setAttribute("points", points.map(point => `${point.x},${point.y}`).join(" "));
  return line;
}

function circle(point, radius, className) {
  const item = svg("circle", className);
  item.setAttribute("cx", point.x);
  item.setAttribute("cy", point.y);
  item.setAttribute("r", radius);
  return item;
}

elements.startBtn.addEventListener("click", () => startSession(false));
elements.introRecommendedBtn.addEventListener("click", () => startSession(true));
elements.introRetryBtn.addEventListener("click", retry);
elements.commitBtn.addEventListener("click", () => {
  if (selectedAction) {
    applyAction(selectedAction.key);
  }
});
elements.runExecuteBtn.addEventListener("click", runExecute);
elements.recommendedBtn.addEventListener("click", () => queueRecommendedPlan("hud"));
elements.clearPlanBtn.addEventListener("click", clearPlanQueue);
elements.retryBtn.addEventListener("click", retry);
elements.debriefRetryBtn.addEventListener("click", retry);

document.addEventListener("pointerdown", event => {
  const button = event.target.closest("button");
  if (!button) {
    return;
  }

  if (button.disabled) {
    playDenySound();
    return;
  }

  playConfirmSound();
});

init().catch(error => {
  console.error(error);
  elements.eventList.textContent = error.message;
});
