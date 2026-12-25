using System;

namespace PhoenixBreach.NativeLogic
{
    public enum ReceiptOutcome { Waiting, Arrived, Interrupted, Rejected, ActorRemoved }
    /// <summary>
    /// Observes native action lifetime; never drives movement or refunds costs.
    /// Two distinct idle observations allow native completion side effects to settle.
    /// This is deterministic bookkeeping for ordered observations, not battle determinism.
    /// </summary>
    public sealed class ActionReceipt
    {
        private readonly long startedFrame;
        private long lastFrame = -1, completionFrame = -1;
        private int idleFrames;
        private bool admitted;
        public bool StartFailureReported {get;private set;}
        public ActionReceipt(long frame) { if(frame<0) throw new ArgumentOutOfRangeException(nameof(frame)); startedFrame=frame; }
        public ReceiptOutcome Outcome {get;private set;} = ReceiptOutcome.Waiting;
        public void RecordAdmission() { admitted=true; }
        public void RecordStartFailure() { StartFailureReported=true; }
        public void RecordCompletion(long frame)
        { if(frame<startedFrame) throw new ArgumentOutOfRangeException(nameof(frame)); completionFrame=Math.Max(completionFrame,frame); }
        public ReceiptOutcome Observe(long frame,bool actorExists,bool actorAlive,bool nativeBusy,bool atDestination)
        {
            if(frame<startedFrame || frame<lastFrame) throw new ArgumentOutOfRangeException(nameof(frame));
            if(Outcome!=ReceiptOutcome.Waiting) return Outcome;
            if(!actorExists) return Outcome=ReceiptOutcome.ActorRemoved;
            if(frame==lastFrame) return Outcome;
            lastFrame=frame;
            if(nativeBusy) { admitted=true; idleFrames=0; return Outcome; }
            if(frame<=Math.Max(startedFrame,completionFrame)) { idleFrames=0; return Outcome; }
            idleFrames++;
            if(idleFrames<2) return Outcome;
            if(atDestination && actorAlive) return Outcome=ReceiptOutcome.Arrived;
            if(admitted || completionFrame>=startedFrame) return Outcome=ReceiptOutcome.Interrupted;
            // A rejected start or an idle unacknowledged request must not hold input forever.
            return Outcome=ReceiptOutcome.Rejected;
        }
    }
}

