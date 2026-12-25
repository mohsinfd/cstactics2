using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Base.UI;
using Base.Input;
using HarmonyLib;
using PhoenixBreach.Planning;
using PhoenixBreach.NativeLogic;
using PhoenixPoint.Common.Core;
using PhoenixPoint.Modding;
using PhoenixPoint.Tactical.Entities;
using PhoenixPoint.Tactical.Entities.Abilities;
using PhoenixPoint.Tactical.Entities.Statuses;
using PhoenixPoint.Tactical.Entities.Weapons;
using PhoenixPoint.Tactical.Levels;
using PhoenixPoint.Tactical.View;

using UnityEngine;
using UnityEngine.UI;

namespace PhoenixBreach.Native
{
    public sealed class BreachSettings : ModConfig
    {
        // Controlled manual experiments only; the reaction exposure barrier is not verified.
        public bool EnableConcurrentMovementExperiment = false;
    }
    public sealed class BreachMod : ModMain
    {
        internal static OrderBoard Board;
        private Harmony audit;
        public override bool CanSafelyDisable => Board == null || !Board.HasUnsettled;
        public override void OnModEnabled()
        {
            Board = ModGO.AddComponent<OrderBoard>();
            Board.Main = this;
            audit = (Harmony)HarmonyInstance;
            audit.PatchAll(typeof(BreachMod).Assembly);
            Logger.LogInfo("BREACH_PREVIEW_ENABLED code-only build; runtime validation pending");
        }
        public override void OnModDisabled()
        {
            if (Board != null) Board.Detach();
            Board = null;
            if (audit != null) audit.UnpatchAll(audit.Id);
        }
    }
    public sealed class BreachTactical : ModTactical
    {
        public override void OnTacticalStart() { if (BreachMod.Board != null) BreachMod.Board.Attach(Controller); }
        public override void OnTacticalEnd() { if (BreachMod.Board != null) BreachMod.Board.Detach(); base.OnTacticalEnd(); }
    }
    internal sealed class NativeMove : IPreparedMove
    {
        public NativeMove(MoveOrder order,TacticalActor actor,MoveAbility ability,TacticalAbilityTarget target)
        { ActorId=order.ActorId; Destination=order.Destination; Actor=actor; Ability=ability; Target=target; }
        public int ActorId {get;}
        internal readonly WorldPoint Destination;
        internal readonly TacticalActor Actor;
        internal readonly MoveAbility Ability;
        internal readonly TacticalAbilityTarget Target;
        internal long Generation,Execution;
        internal int StartedFrame;
        internal bool Launched,Settled;
        internal TacticalAbilityTarget SubmittedTarget;
        internal ActionReceipt Receipt;
    }
    public sealed class OrderBoard : MonoBehaviour, IMovePort<NativeMove>
    {
        internal BreachMod Main;
        private readonly OrderPlan<NativeMove> plan = new OrderPlan<NativeMove>(5);
        private readonly List<NativeMove> running = new List<NativeMove>();
        private readonly Queue<NativeMove> sequential = new Queue<NativeMove>();
        private readonly Dictionary<int,float> stagedDistances = new Dictionary<int,float>();
        private TacticalLevelController level;
        private TacticalViewState initiatingState;
        private MethodInfo activateHelper;
        private bool together,waitingBridgeEntered,disabled,refreshWhenIdle;
        private string notice="Select an operator, hover a destination, then press F6.";
        private GameObject hud;
        private RectTransform panelRect;
        private Text body,status;
        private Button togetherButton;
        private bool ConcurrentExperimentEnabled => Main!=null && Main.Config is BreachSettings settings && settings.EnableConcurrentMovementExperiment;
        public bool HasUnsettled => !disabled && (sequential.Count!=0 || running.Any(x=>!x.Settled) || (plan.Phase==PlanPhase.Executing && plan.PendingActorIds.Count!=0));
        private Vector3 V(WorldPoint p) => new Vector3(p.X,p.Y,p.Z);
        internal void Attach(TacticalLevelController controller)
        {
            Detach(); disabled=false; level=controller;
            activateHelper=AccessTools.Method(typeof(TacticalViewState),"ActivateAbility",new[]{typeof(TacticalAbility),typeof(TacticalAbilityTarget),typeof(StateStackAction),typeof(Func<TacticalAbility,bool>)});
            level.AbilityActivatingEvent += NativeActivating;
            level.AbilityExecutedEvent += NativeExecuted;
            BuildHud(); RefreshHud();
        }
        internal void Detach()
        {
            disabled=true;
            if(level!=null) { level.AbilityActivatingEvent-=NativeActivating; level.AbilityExecutedEvent-=NativeExecuted; }
            if(plan.Phase==PlanPhase.Executing) plan.FailExecution(plan.Generation,plan.ExecutionId,"Tactical context detached.");
            sequential.Clear(); running.Clear(); stagedDistances.Clear();
            // A native callback can detach during Start. Fault stops remaining dispatch;
            // a later Attach resets the epoch once the commit stack has unwound.
            try { plan.Reset(checked(plan.Generation+1)); }
            catch(InvalidOperationException) { }
            level=null; initiatingState=null; waitingBridgeEntered=false; refreshWhenIdle=false;
            if(hud!=null) Destroy(hud);
            hud=null;
        }
                private static readonly Type CharacterSelectedStateType = AccessTools.TypeByName("PhoenixPoint.Tactical.View.ViewStates.UIStateCharacterSelected");
        private static bool IsCharacterSelectedState(object value) => value!=null && CharacterSelectedStateType!=null && CharacterSelectedStateType.IsInstanceOfType(value);
        private static bool TutorialAllows(object state,Vector3 destination)
        {
            // The selected-state owner is internal in the distributed SDK. Preserve its native restriction via reflection.
            var property=state==null?null:AccessTools.Property(state.GetType(),"ForcedSelectionTarget");
            if(property==null) return false;
            var restriction=property.GetValue(state,null);
            if(restriction==null) return true;
            var check=AccessTools.Method(restriction.GetType(),"CheckSelectionTarget",new[]{typeof(Vector3)});
            return check!=null && (bool)check.Invoke(restriction,new object[]{destination});
        }
                private InputController NativeInput => Main==null?null:Main.GetGame().GetComponent<InputController>();
        private bool ModalInputBlocked
        {
            get
            {
                if(level==null || level.View==null || level.View.PromptsManager.HasPendingPrompts) return true;
                var input=NativeInput;
                return input==null || input.HaveOverrideInput || input.OverrideEventHandlers.Count!=0 || input.PlatformInput.IsOnScreenKeyboardShown;
            }
        }
        private bool AcceptsMoveInput
        {
            get
            {
                if(ModalInputBlocked) return false;
                var input=NativeInput;
                return input.CallHandlers && input.IsKeyboardAndMouseAllowedAndSupported && input.GetActiveAction("Right Mouse Click Move")!=null;
            }
        }
        private bool IsPlayerTurn => level!=null && level.CurrentFaction!=null && level.CurrentFaction.IsViewerFaction && level.CurrentFaction.IsPlayingTurn;
        private bool NativeBusy => level!=null && level.View!=null && (level.View.CameraDirector.Busy || level.View.IsWaitingForActiveAndQueuedAbilitiesAndMapUpdate());
        private TacticalActor Actor(int id) => level==null?null:level.Map.GetActors<TacticalActor>().FirstOrDefault(a=>a.GetInstanceID()==id);
        private bool ActorReady(TacticalActor actor)
        {
            return IsPlayerTurn && actor!=null && actor.InPlay && actor.IsAlive && !actor.IsDisabled && !actor.HasEndedTurn
                && actor.DuringOwnTurn && actor.TacticalFaction==level.CurrentFaction && !actor.HasExecutingAbility()
                && actor.TacticalNav!=null && !actor.TacticalNav.IsNavigating;
        }
        private void Update()
        {
            if(disabled || level==null) return;
            if(hud!=null) hud.SetActive(!level.InTutorialMode && !ModalInputBlocked);
            try
            {
                ObserveRunning();
                if(plan.Phase==PlanPhase.Executing && !together && sequential.Count>0 && !running.Any(x=>x.Launched&&!x.Settled) && !NativeBusy && !ModalInputBlocked) StartNextSequential();
                if(refreshWhenIdle && !HasUnsettled && !NativeBusy && !ModalInputBlocked)
                {
                    refreshWhenIdle=false;
                    level.View.UpdateSquadMembersActionAndWillPoints();
                    // The existing UIStateWaiting owns selection and game-over transitions.
                }
                if(Input.GetKeyDown(KeyCode.F6)) StageHovered();
                if(Input.GetKeyDown(KeyCode.F7)) Execute(true);
                if(Input.GetKeyDown(KeyCode.F8)) RemoveSelected();
                RefreshHud();
            }
            catch(Exception ex) { Fail("Coordinator error: " + ex.GetBaseException().Message); }
        }
        private void StageHovered()
        {
            if(level.InTutorialMode) { notice="Complete or skip the tutorial before staging coordinated orders."; return; }
            if(!IsPlayerTurn || NativeBusy || HasUnsettled || !AcceptsMoveInput || level.View.IsCursorOverGUI()) { notice="Wait for the current actions to settle, then hover a ground destination."; return; }
            var view=level.View;
            var selectionState=view.CurrentState;
            var actor=view.SelectedActor;
            if(!IsCharacterSelectedState(selectionState) || !ActorReady(actor)) { notice="Select an available operator first."; return; }
            var pick=view.SelectAtCursor();
            if(pick.Actor!=null) { notice="Hover an empty ground destination."; return; }
            var p=pick.ActionGridPos;
            var point=new WorldPoint(p.x,p.y,p.z);
            if(!point.IsFinite) { notice="No valid ground position under the cursor."; return; }
            if(!TutorialAllows(selectionState,p)) { notice="Complete the current tutorial instruction first."; return; }
            var move=actor.GetAbility<MoveAbility>();
            var valid=move==null?null:move.GetTargetDataFor(p);
            if(valid==null || !move.IsEnabled()) { notice="That operator cannot reach this destination now."; return; }
            if(plan.TryStage(actor.GetInstanceID(),new WorldPoint(valid.Position.x,valid.Position.y,valid.Position.z),out var reason))
            { stagedDistances[actor.GetInstanceID()]=valid.PathLength; notice="Move staged for " + actor.DisplayName + ". Orders spend points only when executed."; }
            else notice=reason;
        }
        private void RemoveSelected()
        {
            var selected=level==null?null:level.View.SelectedActor;
            if(selected==null) return;
            if(plan.TryRemove(selected.GetInstanceID(),out var reason)) { stagedDistances.Remove(selected.GetInstanceID()); notice="Staged move removed."; } else notice=reason;
        }
        private void ClearDraft()
        {
            if(plan.TryClear(out var reason)) { stagedDistances.Clear(); notice="Draft cleared."; } else notice=reason;
        }
        private bool ArmedOverwatchExists()
        {
            // Conservative feasibility guard, not a shipping information/visibility rule.
            return level.Map.GetActors<TacticalActor>().Any(a=>a.InPlay && a.IsAlive && a.Status!=null && a.Status.GetStatus<OverwatchStatus>()!=null);
        }
        private void Execute(bool concurrent)
        {
            if(level==null || level.InTutorialMode) { notice="Coordinated orders are disabled during tutorials."; return; }
            if(!IsPlayerTurn || NativeBusy || HasUnsettled || !AcceptsMoveInput) { notice="Wait for native actions and prompts to finish."; return; }
            if(activateHelper==null) { notice="This game version's native input-wait helper is unavailable."; return; }
            if(!IsCharacterSelectedState(level.View.CurrentState)) { notice="Select an operator before executing."; return; }
            if(concurrent && !ConcurrentExperimentEnabled) { notice="Concurrent movement is locked pending reaction validation. Use In sequence in this preview."; return; }
            if(concurrent && plan.Orders.Count>1 && ArmedOverwatchExists())
            { notice="Concurrent reactions are not verified in this preview. Use Execute in sequence for this state."; return; }
            together=concurrent; initiatingState=level.View.CurrentState; waitingBridgeEntered=false;
            if(plan.TryExecute(this,out var reason))
            { notice=concurrent?"Executing staged moves together.":"Executing staged moves in sequence."; stagedDistances.Clear(); refreshWhenIdle=true; }
            else { notice=reason; if(plan.Phase==PlanPhase.Faulted) CancelUnlaunched(); }
        }
        bool IMovePort<NativeMove>.TryPrepare(MoveOrder order,out NativeMove prepared,out string error)
        {
            prepared=null;
            if(order.Generation!=plan.Generation || !ActorReady(Actor(order.ActorId))) { error="An operator is no longer available. Draft retained."; return false; }
            var actor=Actor(order.ActorId); var move=actor.GetAbility<MoveAbility>();
            var selectionState=level.View.CurrentState;
            if(!IsCharacterSelectedState(selectionState) || !TutorialAllows(selectionState,V(order.Destination)))
            { error="The tutorial restricts this destination."; return false; }
            var data=move==null?null:move.GetTargetDataFor(V(order.Destination));
            if(data==null || !move.IsEnabled() || Vector3.Distance(data.Position,V(order.Destination))>0.1f)
            { error="A route changed or is no longer affordable. Draft retained."; return false; }
            prepared=new NativeMove(order,actor,move,data.ToTarget()); error=""; return true;
        }
        void IMovePort<NativeMove>.Start(NativeMove prepared)
        {
            if(disabled || level==null || level.InTutorialMode) throw new InvalidOperationException("Tactical context ended during dispatch.");
            prepared.Generation=plan.Generation; prepared.Execution=plan.ExecutionId;
            running.Add(prepared);
            if(together) ActivateNative(prepared,prepared.Target); else sequential.Enqueue(prepared);
        }
        private void ActivateNative(NativeMove move,TacticalAbilityTarget target)
        {
            move.Launched=true; move.StartedFrame=Time.frameCount;
            move.SubmittedTarget=target; move.Receipt=new ActionReceipt(Time.frameCount);
            try
            {
                if(!waitingBridgeEntered)
                {
                    Func<TacticalAbility,bool> hold=_=>!disabled && HasUnsettled;
                    activateHelper.Invoke(initiatingState,new object[]{move.Ability,target,StateStackAction.ClearStackAndPush,hold});
                    waitingBridgeEntered=true;
                }
                else move.Ability.Activate(target);
                bool accepted=move.Ability.IsEnqueued || move.Ability.IsExecuting || move.Actor.HasExecutingAbility()
                    || (move.Actor.TacticalNav!=null && move.Actor.TacticalNav.IsNavigating);
                if(accepted) move.Receipt.RecordAdmission();
                else if(Vector3.Distance(move.Actor.Pos,V(move.Destination))>0.25f)
                    throw new InvalidOperationException("Native movement did not acknowledge the order.");
                Log("BREACH_START actor="+move.ActorId+" generation="+move.Generation+" execution="+move.Execution+" together="+together);
            }
            catch { move.Receipt.RecordStartFailure(); throw; }
        }
        private void NativeActivating(TacticalAbility ability,object parameter)
        {
            try
            {
                var match=running.FirstOrDefault(x=>x.Launched && !x.Settled && x.Ability==ability && ReferenceEquals(x.SubmittedTarget,parameter));
                if(match!=null) Log("BREACH_NATIVE_REQUEST actor="+match.ActorId+" execution="+match.Execution);
            }
            catch(Exception) { }
        }
        private void NativeExecuted(TacticalAbility ability,object parameter)
        {
            try
            {
                var match=running.FirstOrDefault(x=>x.Launched && !x.Settled && x.Ability==ability && ReferenceEquals(x.SubmittedTarget,parameter));
                if(match!=null) { match.Receipt.RecordCompletion(Time.frameCount); Log("BREACH_NATIVE_FINISHED actor="+match.ActorId+" execution="+match.Execution); }
            }
            catch(Exception) { }
        }
        private void StartNextSequential()
        {
            if(disabled || level==null || level.InTutorialMode) { Fail("Tactical context changed. Unstarted orders canceled."); return; }
            var next=sequential.Dequeue();
            if(!ActorReady(next.Actor)) { Fail("A queued operator became unavailable. Unstarted orders were canceled."); return; }
            var fresh=next.Ability.GetTargetDataFor(V(next.Destination));
            if(fresh==null || !next.Ability.IsEnabled() || Vector3.Distance(fresh.Position,V(next.Destination))>0.1f)
            { Fail("A queued route changed. Unstarted orders were canceled."); return; }
            ActivateNative(next,fresh.ToTarget());
        }
        private void ObserveRunning()
        {
            foreach(var move in running)
            {
                if(move.Settled || !move.Launched) continue;
                var actor=move.Actor;
                bool exists=actor!=null;
                bool busy=exists && (move.Ability.IsEnqueued || move.Ability.IsExecuting || actor.HasExecutingAbility() || (actor.TacticalNav!=null && actor.TacticalNav.IsNavigating));
                bool atDestination=exists && Vector3.Distance(actor.Pos,V(move.Destination))<0.25f;
                var outcome=move.Receipt.Observe(Time.frameCount,exists,exists&&actor.IsAlive,busy,atDestination);
                if(outcome!=ReceiptOutcome.Waiting) Settle(move,outcome.ToString());
            }
            if(plan.Phase==PlanPhase.Planning && running.Count>0 && !HasUnsettled)
            { running.Clear(); notice="Actions settled. You can stage the next orders."; }
        }
        private void Settle(NativeMove move,string outcome)
        {
            move.Settled=true;
            plan.CompleteActor(move.ActorId,move.Generation,move.Execution);
            Log("BREACH_SETTLED actor="+move.ActorId+" outcome="+outcome+" execution="+move.Execution);
        }
        private void Fail(string reason)
        {
            if(plan.Phase==PlanPhase.Executing) plan.FailExecution(plan.Generation,plan.ExecutionId,reason);
            notice=reason; CancelUnlaunched(); refreshWhenIdle=true; Log("BREACH_FAULT "+reason);
        }
        private void CancelUnlaunched()
        {
            sequential.Clear();
            foreach(var move in running.Where(x=>!x.Launched&&!x.Settled)) Settle(move,"canceled before start");
        }
        private void ResetFault()
        {
            if(HasUnsettled || NativeBusy) { notice="Started actions must settle before resetting the draft."; return; }
            plan.Reset(checked(plan.Generation+1)); running.Clear(); sequential.Clear(); stagedDistances.Clear();
            notice="Coordinator reset. Native action costs were not refunded.";
        }
        internal void ObserveProjectile(TacticalActor shooter,TacticalAbilityTarget target)
        {
            if(disabled || target==null || shooter==null || target.AttackType.ToString()!="Overwatch") return;
            var victim=target.GetTargetActor();
            if(victim==null || !running.Any(x=>!x.Settled && x.Actor==victim)) return;
            if(victim.TacticalFaction.GetRelationTo(shooter.TacticalFaction)!=FactionRelation.Enemy) return;
            Log("BREACH_OVERWATCH_PROJECTILE target="+victim.GetInstanceID()+" execution="+plan.ExecutionId+" navigating="+running.Count(x=>x.Launched&&!x.Settled&&x.Actor!=null&&x.Actor.TacticalNav!=null&&x.Actor.TacticalNav.IsNavigating));
        }
                internal bool PointerInsidePanel(TacticalView view)
        {
            return !disabled && level!=null && level.View==view && hud!=null && hud.activeInHierarchy && panelRect!=null
                && RectTransformUtility.RectangleContainsScreenPoint(panelRect,Input.mousePosition,null);
        }
        private void Log(string value) { try { if(Main!=null) Main.Logger.LogInfo(value); } catch(Exception) { } }
        private void BuildHud()
        {
            hud=new GameObject("Phoenix Breach planning panel",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            hud.transform.SetParent(transform,false);
            var canvas=hud.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=30000;
            var panel=new GameObject("Planning",typeof(RectTransform),typeof(Image)); panel.transform.SetParent(hud.transform,false);
            var rect=panel.GetComponent<RectTransform>(); panelRect=rect; rect.anchorMin=rect.anchorMax=new Vector2(1,0); rect.pivot=new Vector2(1,0); rect.sizeDelta=new Vector2(450,330); rect.anchoredPosition=new Vector2(-16,150);
            panel.GetComponent<Image>().color=new Color(0.035f,0.055f,0.07f,0.96f);
            panel.GetComponent<Image>().raycastTarget=true;
            MakeText(panel.transform,"COORDINATED ORDERS · FEASIBILITY PREVIEW",12,12,426,24,15);
            MakeText(panel.transform,"Select an operator. Hover ground + F6 to stage.\nF7: together · F8: remove selected draft",12,40,426,42,13);
            body=MakeText(panel.transform,"",12,88,426,112,14);
            status=MakeText(panel.transform,"",12,204,426,54,13);
            togetherButton=MakeButton(panel.transform,"Together (test)",12,268,132,28,()=>Execute(true));
            MakeButton(panel.transform,"In sequence",158,268,132,28,()=>Execute(false));
            MakeButton(panel.transform,"Clear draft",304,268,132,28,ClearDraft);
            MakeButton(panel.transform,"Reset fault",304,300,132,24,ResetFault);
        }
        private Text MakeText(Transform parent,string text,float x,float y,float w,float h,int size)
        {
            var go=new GameObject("Label",typeof(RectTransform),typeof(Text)); go.transform.SetParent(parent,false);
            Position(go.GetComponent<RectTransform>(),x,y,w,h);
            var label=go.GetComponent<Text>(); label.font=Resources.GetBuiltinResource<Font>("Arial.ttf"); label.fontSize=size; label.color=Color.white; label.text=text; label.raycastTarget=false; return label;
        }
        private Button MakeButton(Transform parent,string label,float x,float y,float w,float h,Action click)
        {
            var go=new GameObject(label,typeof(RectTransform),typeof(Image),typeof(Button)); go.transform.SetParent(parent,false); Position(go.GetComponent<RectTransform>(),x,y,w,h);
            go.GetComponent<Image>().color=new Color(0.14f,0.24f,0.28f,1); go.GetComponent<Button>().onClick.AddListener(()=>{try{click();}catch(Exception ex){Fail(ex.GetBaseException().Message);}});
            var text=MakeText(go.transform,label,0,0,w,h,13); text.alignment=TextAnchor.MiddleCenter;
            return go.GetComponent<Button>();
        }
        private static void Position(RectTransform rect,float x,float y,float w,float h)
        { rect.anchorMin=rect.anchorMax=new Vector2(0,1); rect.pivot=new Vector2(0,1); rect.anchoredPosition=new Vector2(x,-y); rect.sizeDelta=new Vector2(w,h); }
        private void RefreshHud()
        {
            if(body==null || status==null) return;
            if(togetherButton!=null) togetherButton.interactable=ConcurrentExperimentEnabled;
            var lines=new List<string>();
            foreach(var order in plan.Orders)
            { var actor=Actor(order.ActorId); stagedDistances.TryGetValue(order.ActorId,out var distance); lines.Add((actor==null?"Unavailable operator":actor.DisplayName)+" · staged move "+distance.ToString("0.#")+" m"); }
            body.text=lines.Count==0?(plan.Phase==PlanPhase.Executing?"Orders executing…":"No moves staged."):string.Join("\n",lines);
            status.text=notice;
        }
    }
    [HarmonyPatch(typeof(Weapon),"FireProjectile")]
    internal static class NativeProjectileAudit
    {
        private static void Postfix(TacticalActor sourceActor,TacticalAbilityTarget target,object __result)
        { try { if(__result!=null && BreachMod.Board!=null) BreachMod.Board.ObserveProjectile(sourceActor,target); } catch(Exception) { } }
    }
    // Preserve native GUI blocking and cover the EventSystem's stale-hover frame at our own panel only.
    [HarmonyPatch(typeof(TacticalView),"IsCursorOverGUI")]
    internal static class PlanningPanelPointerShield
    {
        private static void Postfix(TacticalView __instance,ref bool __result)
        {
            try { if(!__result && BreachMod.Board!=null) __result=BreachMod.Board.PointerInsidePanel(__instance); }
            catch(Exception) { }
        }
    }}







