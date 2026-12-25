using PhoenixBreach.Planning;
using PhoenixBreach.NativeLogic;

internal sealed class Prepared : IPreparedMove
{
    public Prepared(int id) { ActorId = id; }
    public int ActorId { get; set; }
}
internal sealed class Port : IMovePort<Prepared>
{
    public readonly List<string> Trace = new();
    public Func<MoveOrder, Prepared> Prepare;
    public Func<MoveOrder, bool> Reject;
    public Action<Prepared> Started;
    public bool TryPrepare(MoveOrder order, out Prepared prepared, out string error)
    {
        Trace.Add("prepare:" + order.ActorId);
        if (Reject != null && Reject(order)) { prepared = null; error = "unavailable:" + order.ActorId; return false; }
        prepared = Prepare == null ? new Prepared(order.ActorId) : Prepare(order);
        error = "";
        return true;
    }
    public void Start(Prepared prepared) { Trace.Add("start:" + prepared.ActorId); Started?.Invoke(prepared); }
}
internal static class Program
{
    private static int passed, failed;
    private static readonly List<object> results = new();
    private static WorldPoint P(float x) => new(x,0,0);
    private static void Require(bool condition, string message="requirement failed") { if (!condition) throw new Exception(message); }
    private static void Throws<T>(Action action) where T:Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception("Expected " + typeof(T).Name);
    }
    private static OrderPlan<Prepared> Plan(params int[] ids)
    {
        var plan = new OrderPlan<Prepared>();
        for (int i=0;i<ids.Length;i++) Require(plan.TryStage(ids[i],P(10+i*2),out _));
        return plan;
    }
    private static void Test(string name, Action check)
    {
        try { check(); passed++; results.Add(new {name,status="passed"}); Console.WriteLine("PASS " + name); }
        catch (Exception ex) { failed++; results.Add(new {name,status="failed",error=ex.Message}); Console.WriteLine("FAIL " + name + ": " + ex.Message); }
    }
    public static int Main(string[] args)
    {
        Test("staging spends nothing and never touches a port", () => { var p=Plan(1,2); Require(p.Phase==PlanPhase.Planning && p.ExecutionId==0 && p.PendingActorIds.Count==0); });
        Test("invalid capacity and actor zero rejected", () => { Throws<ArgumentOutOfRangeException>(()=>new OrderPlan<Prepared>(0)); Throws<ArgumentOutOfRangeException>(()=>new OrderPlan<Prepared>(11)); Require(!Plan().TryStage(0,P(1),out _)); });
        Test("nonfinite destinations cannot enter plan", () => { var p=Plan(); Require(!p.TryStage(1,new(float.NaN,0,0),out _)); Require(!p.TryStage(1,new(0,float.PositiveInfinity,0),out _)); Require(!p.TryStage(1,new(0,0,float.NegativeInfinity),out _)); Require(p.Orders.Count==0); });
        Test("upsert preserves priority and bounded capacity", () => { var p=new OrderPlan<Prepared>(2); Require(p.TryStage(1,P(1),out _)); Require(p.TryStage(2,P(2),out _)); Require(p.TryStage(1,P(3),out _)); Require(!p.TryStage(3,P(4),out _)); Require(p.Orders[0].ActorId==1 && p.Orders[0].Destination.X==3 && p.Orders[1].ActorId==2); });
        Test("duplicate endpoints rejected without replacing prior draft", () => { var p=Plan(1,2); Require(!p.TryStage(2,p.Orders[0].Destination,out _)); Require(p.Orders[1].Destination.X==12); });
        Test("endpoint minimum separation boundary is stable", () => { var p=Plan(); Require(p.TryStage(1,P(0),out _)); Require(!p.TryStage(2,P(0.009f),out _)); Require(p.TryStage(2,P(0.01f),out _)); });
        Test("finite extreme coordinates do not overflow collision comparison", () => { var p=Plan(); Require(p.TryStage(1,P(float.MaxValue),out _)); Require(p.TryStage(2,P(-float.MaxValue),out _)); });
        Test("remove and clear affect only editable draft", () => { var p=Plan(1,2); Require(p.TryRemove(1,out _)); Require(!p.TryRemove(9,out _)); Require(p.Orders.Count==1 && p.Orders[0].ActorId==2); Require(p.TryClear(out _) && p.Orders.Count==0); });
        Test("order snapshots are detached and immutable", () => { var p=Plan(1); var snap=p.Orders; Require(p.TryStage(1,P(50),out _)); Require(snap[0].Destination.X==10); var list=(IList<MoveOrder>)snap; Throws<NotSupportedException>(()=>list.Clear()); });
        Test("empty plan and absent port cannot dispatch", () => { Require(!Plan().TryExecute(new Port(),out _)); Require(!Plan(1).TryExecute(null,out _)); });
        Test("invalid later order starts nothing and preserves full draft", () => { var p=Plan(1,2); var port=new Port {Reject=o=>o.ActorId==2}; Require(!p.TryExecute(port,out _)); Require(port.Trace.SequenceEqual(new[]{"prepare:1","prepare:2"})); Require(p.Orders.Count==2 && p.Phase==PlanPhase.Planning && p.ExecutionId==0); });
        Test("preparation exception starts nothing", () => { var p=Plan(1,2); var port=new Port {Prepare=o=>o.ActorId==2?throw new InvalidOperationException("bad path"):new Prepared(o.ActorId)}; Require(!p.TryExecute(port,out var error)); Require(error.Contains("bad path") && !port.Trace.Any(x=>x.StartsWith("start:")) && p.Orders.Count==2); });
        Test("null and mismatched prepared identity are rejected", () => { Require(!Plan(1).TryExecute(new Port{Prepare=_=>null},out _)); Require(!Plan(1).TryExecute(new Port{Prepare=_=>new Prepared(2)},out _)); });
        Test("reused mutable preparation object rejected before native starts", () => { var p=Plan(1,2); var scratch=new Prepared(0); var port=new Port{Prepare=o=>{scratch.ActorId=o.ActorId; return scratch;}}; Require(!p.TryExecute(port,out _)); Require(!port.Trace.Any(x=>x.StartsWith("start:")) && p.ExecutionId==0); });
        Test("all preparations happen before the first start", () => { var p=Plan(1,2); var port=new Port(); Require(p.TryExecute(port,out _)); Require(port.Trace.SequenceEqual(new[]{"prepare:1","prepare:2","start:1","start:2"})); Require(p.Orders.Count==0 && p.PendingActorIds.SequenceEqual(new[]{1,2})); });
        Test("busy batch rejects edits and nested execution", () => { var p=Plan(1,2); Require(p.TryExecute(new Port(),out _)); Require(!p.TryStage(3,P(30),out _)); Require(!p.TryRemove(1,out _)); Require(!p.TryClear(out _)); Require(!p.TryExecute(new Port(),out _)); });
        Test("preparation callbacks cannot mutate or reset the plan", () => { var p=Plan(1,2); var port=new Port{Prepare=o=>{Require(!p.TryClear(out _)); Require(!p.TryStage(3,P(30),out _)); Require(!p.TryExecute(new Port(),out _)); Throws<InvalidOperationException>(()=>p.Reset(2)); return new Prepared(o.ActorId);}}; Require(p.TryExecute(port,out _)); });
        Test("completion before an actor starts cannot release that actor", () => { var p=Plan(1,2); var port=new Port{Started=x=>{if(x.ActorId==1) Require(!p.CompleteActor(2,p.Generation,p.ExecutionId));}}; Require(p.TryExecute(port,out _)); Require(p.PendingActorIds.Count==2); });
        Test("synchronous completions are safe and do not reopen dispatch", () => { var p=Plan(1,2); var port=new Port{Started=x=>{Require(p.Phase==PlanPhase.Executing); Require(p.CompleteActor(x.ActorId,p.Generation,p.ExecutionId)); Require(!p.TryStage(3,P(30),out _)); Require(!p.TryClear(out _));}}; Require(p.TryExecute(port,out _)); Require(p.Phase==PlanPhase.Planning && p.PendingActorIds.Count==0 && p.Orders.Count==0); });
        Test("pending snapshots survive later completion", () => { var p=Plan(1,2); Require(p.TryExecute(new Port(),out _)); var snap=p.PendingActorIds; Require(p.CompleteActor(1,p.Generation,p.ExecutionId)); Require(snap.Count==2 && p.PendingActorIds.Count==1); });
        Test("unknown duplicate and stale callbacks rejected", () => { var p=Plan(1,2); Require(p.TryExecute(new Port(),out _)); Require(!p.CompleteActor(8,p.Generation,p.ExecutionId)); Require(!p.CompleteActor(1,p.Generation+1,p.ExecutionId)); Require(!p.CompleteActor(1,p.Generation,p.ExecutionId+1)); Require(p.CompleteActor(1,p.Generation,p.ExecutionId)); Require(!p.CompleteActor(1,p.Generation,p.ExecutionId)); });
        Test("previous batch completion cannot release reused actor", () => { var p=Plan(1); Require(p.TryExecute(new Port(),out _)); long old=p.ExecutionId; Require(p.CompleteActor(1,p.Generation,old)); Require(p.TryStage(1,P(25),out _)); Require(p.TryExecute(new Port(),out _)); Require(p.ExecutionId>old && !p.CompleteActor(1,p.Generation,old) && p.PendingActorIds.Count==1); });
        Test("completion of every native action returns to planning", () => { var p=Plan(1,2); Require(p.TryExecute(new Port(),out _)); Require(p.CompleteActor(2,p.Generation,p.ExecutionId)); Require(p.Phase==PlanPhase.Executing); Require(p.CompleteActor(1,p.Generation,p.ExecutionId)); Require(p.Phase==PlanPhase.Planning); });
        Test("partial native start fault never starts remaining actors or implies rollback", () => { var p=Plan(1,2,3); var effects=new List<int>(); var port=new Port{Started=x=>{effects.Add(x.ActorId); if(x.ActorId==2) throw new InvalidOperationException("native failed after side effect");}}; Require(!p.TryExecute(port,out _)); Require(effects.SequenceEqual(new[]{1,2}) && p.Phase==PlanPhase.Faulted && p.Orders.Count==3); Require(p.PendingActorIds.SequenceEqual(new[]{1,2})); Require(!p.TryClear(out _) && !p.TryStage(4,P(40),out _)); Require(p.CompleteActor(1,p.Generation,p.ExecutionId)); Require(p.CompleteActor(2,p.Generation,p.ExecutionId)); Require(p.Phase==PlanPhase.Faulted); });
        Test("synchronous completion followed by exception remains faulted", () => { var p=Plan(1,2); var port=new Port{Started=x=>{Require(p.CompleteActor(x.ActorId,p.Generation,p.ExecutionId)); throw new Exception("after completion");}}; Require(!p.TryExecute(port,out _)); Require(p.Phase==PlanPhase.Faulted && !port.Trace.Contains("start:2")); });
        Test("mutated later preparation faults without dispatching wrong actor", () => { var p=Plan(1,2); var prepared=new Dictionary<int,Prepared>(); var port=new Port{Prepare=o=>prepared[o.ActorId]=new Prepared(o.ActorId),Started=x=>{if(x.ActorId==1)prepared[2].ActorId=99;}}; Require(!p.TryExecute(port,out _)); Require(p.Phase==PlanPhase.Faulted && !port.Trace.Contains("start:99") && !port.Trace.Contains("start:2")); });
        Test("async failure keeps fault through completion", () => { var p=Plan(1,2); Require(p.TryExecute(new Port(),out _)); Require(p.FailExecution(p.Generation,p.ExecutionId,"native route invalidated")); Require(p.CompleteActor(1,p.Generation,p.ExecutionId)); Require(p.CompleteActor(2,p.Generation,p.ExecutionId)); Require(p.Phase==PlanPhase.Faulted && p.FaultReason.Contains("route invalidated")); });
        Test("synchronous explicit fault stops later dispatch", () => { var p=Plan(1,2); var port=new Port{Started=x=>Require(p.FailExecution(p.Generation,p.ExecutionId,"cancel from native callback"))}; Require(!p.TryExecute(port,out _)); Require(p.Phase==PlanPhase.Faulted && !port.Trace.Contains("start:2") && p.Orders.Count==2); });
        Test("invalid async faults cannot corrupt a new execution", () => { var p=Plan(1); Require(!p.FailExecution(1,0,"idle")); Require(p.TryExecute(new Port(),out _)); Require(!p.FailExecution(2,p.ExecutionId,"stale")); Require(!p.FailExecution(p.Generation,p.ExecutionId+1,"stale")); Throws<ArgumentException>(()=>p.FailExecution(p.Generation,p.ExecutionId," ")); Require(p.Phase==PlanPhase.Executing); });
        Test("reset advances epoch and rejects old completion and fault", () => { var p=Plan(1); Require(p.TryExecute(new Port(),out _)); long old=p.ExecutionId; p.Reset(2); Require(p.Phase==PlanPhase.Planning && p.PendingActorIds.Count==0); Require(!p.CompleteActor(1,1,old) && !p.FailExecution(1,old,"old")); Throws<ArgumentOutOfRangeException>(()=>p.Reset(2)); Throws<ArgumentOutOfRangeException>(()=>p.Reset(0)); });
        Test("reset is rejected from start callbacks", () => { var p=Plan(1); var port=new Port{Started=_=>Throws<InvalidOperationException>(()=>p.Reset(2))}; Require(p.TryExecute(port,out _)); Require(p.Generation==1); });
        Test("detached snapshots preserve original generation", () => { var p=Plan(1); var snap=p.Orders; p.Reset(2); Require(snap[0].Generation==1 && p.Orders.Count==0); });
        Test("receipt holds an admitted queued action",()=>{var r=new ActionReceipt(10);r.RecordAdmission();Require(r.Observe(11,true,true,true,false)==ReceiptOutcome.Waiting);Require(r.Observe(12,true,true,true,false)==ReceiptOutcome.Waiting);});
        Test("receipt settles arrival only after two distinct idle frames",()=>{var r=new ActionReceipt(10);r.RecordAdmission();Require(r.Observe(11,true,true,false,true)==ReceiptOutcome.Waiting);Require(r.Observe(12,true,true,false,true)==ReceiptOutcome.Arrived);});
        Test("receipt repeated same-frame polling cannot release input",()=>{var r=new ActionReceipt(10);r.RecordAdmission();for(int i=0;i<20;i++)Require(r.Observe(11,true,true,false,true)==ReceiptOutcome.Waiting);Require(r.Observe(12,true,true,false,true)==ReceiptOutcome.Arrived);});
        Test("receipt completion event waits for subsequent native effects",()=>{var r=new ActionReceipt(10);r.RecordAdmission();r.RecordCompletion(12);Require(r.Observe(12,true,true,false,true)==ReceiptOutcome.Waiting);Require(r.Observe(13,true,true,false,true)==ReceiptOutcome.Waiting);Require(r.Observe(14,true,true,false,true)==ReceiptOutcome.Arrived);});
        Test("receipt native activity after completion resets idle barrier",()=>{var r=new ActionReceipt(10);r.RecordAdmission();r.RecordCompletion(12);Require(r.Observe(13,true,true,false,true)==ReceiptOutcome.Waiting);Require(r.Observe(14,true,true,true,true)==ReceiptOutcome.Waiting);Require(r.Observe(15,true,true,false,true)==ReceiptOutcome.Waiting);Require(r.Observe(16,true,true,false,true)==ReceiptOutcome.Arrived);});
        Test("receipt rejected native start never hangs",()=>{var r=new ActionReceipt(10);r.RecordStartFailure();Require(r.StartFailureReported);Require(r.Observe(11,true,true,false,false)==ReceiptOutcome.Waiting);Require(r.Observe(12,true,true,false,false)==ReceiptOutcome.Rejected);});
        Test("receipt action entirely between polls can still settle",()=>{var r=new ActionReceipt(10);r.RecordAdmission();r.RecordCompletion(10);Require(r.Observe(11,true,true,false,false)==ReceiptOutcome.Waiting);Require(r.Observe(12,true,true,false,false)==ReceiptOutcome.Interrupted);});
        Test("receipt canceled queue without callback releases as interrupted",()=>{var r=new ActionReceipt(10);r.RecordAdmission();Require(r.Observe(11,true,true,false,false)==ReceiptOutcome.Waiting);Require(r.Observe(12,true,true,false,false)==ReceiptOutcome.Interrupted);});
        Test("receipt dead actor waits for native death activity",()=>{var r=new ActionReceipt(10);r.RecordAdmission();Require(r.Observe(11,true,false,true,false)==ReceiptOutcome.Waiting);Require(r.Observe(12,true,false,false,false)==ReceiptOutcome.Waiting);Require(r.Observe(13,true,false,false,false)==ReceiptOutcome.Interrupted);});
        Test("receipt removed actor cannot leave a permanent pending order",()=>{var r=new ActionReceipt(10);Require(r.Observe(11,false,false,false,false)==ReceiptOutcome.ActorRemoved);});
        Test("receipt terminal state cannot reopen",()=>{var r=new ActionReceipt(10);r.Observe(11,true,true,false,true);r.Observe(12,true,true,false,true);Require(r.Observe(13,true,true,true,false)==ReceiptOutcome.Arrived);});
        Test("receipt rejects regressing observations",()=>{var r=new ActionReceipt(10);Throws<ArgumentOutOfRangeException>(()=>r.Observe(9,true,true,false,false));r.Observe(12,true,true,true,false);Throws<ArgumentOutOfRangeException>(()=>r.Observe(11,true,true,false,false));});
        Test("receipt unacknowledged idle order is rejected, not silently successful",()=>{var r=new ActionReceipt(10);Require(r.Observe(11,true,true,false,false)==ReceiptOutcome.Waiting);Require(r.Observe(12,true,true,false,false)==ReceiptOutcome.Rejected);});
        Console.WriteLine($"{passed} passed; {failed} failed. These tests do not execute Phoenix Point.");
        if(args.Length>0) File.WriteAllText(args[0],System.Text.Json.JsonSerializer.Serialize(new {passed,failed,scope="Standalone planning policy only; no game or Unity runtime",results},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
        return failed==0?0:1;
    }
}

