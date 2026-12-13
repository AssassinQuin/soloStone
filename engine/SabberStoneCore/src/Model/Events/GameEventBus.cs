using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enums;

namespace SabberStoneCore.Model.Events
{
    /// <summary>A registration identity. Owner is the callback target, including detached trigger/aura instances.</summary>
    public sealed class GameEventSubscription
    {
        public long Ordinal { get; }
        public TriggerManager.TriggerHandler Handler { get; }
        public object Owner => Handler.Target;
        internal Model.Entities.IPlayable EntityOwner { get; }

        internal GameEventSubscription(long ordinal, TriggerManager.TriggerHandler handler)
        {
            Ordinal = ordinal;
            Handler = handler;
            EntityOwner = ResolutionScheduler.OwnerOf(handler.Target);
        }
    }

    /// <summary>Registration-ordered typed transport; no task drains, sorting or resolution phases.</summary>
    public sealed class GameEventBus
    {
        private readonly Dictionary<string, GameEventSubscription[]> _subscriptions = new Dictionary<string, GameEventSubscription[]>();
        private long _nextOrdinal;

        /// <summary>
        /// Diagnostic callback immediately before each subscriber, with its zero-based position
        /// in this invocation snapshot (not its registration ordinal). Not inherited by clones/snapshots.
        /// Observers must not mutate the game.
        /// </summary>
        public Action<IGameEvent, TriggerManager.TriggerHandler, int> Trace { get; set; }

        /// <summary>Immutable registration snapshot in invocation order. Ordinals are local to this bus.</summary>
        public IReadOnlyList<GameEventSubscription> GetSubscriptions(string channel) => Array.AsReadOnly(Snapshot(channel));

        private GameEventSubscription[] Snapshot(string channel) =>
            _subscriptions.TryGetValue(channel, out var entries) ? entries : Array.Empty<GameEventSubscription>();

        internal Dictionary<string, GameEventSubscription[]> Subscriptions => _subscriptions;
        internal bool Contains(string channel, GameEventSubscription entry) => Array.IndexOf(Snapshot(channel), entry) >= 0;

        internal bool HasSubscribers<T>() where T : struct, IGameEvent => Snapshot(default(T).Channel).Length != 0;

        internal void Subscribe<T>(TriggerManager.TriggerHandler handler) where T : struct, IGameEvent
        {
            if (handler == null) return;
            string channel = default(T).Channel;
            var current = Snapshot(channel);
            var added = handler.GetInvocationList();
            var next = new GameEventSubscription[current.Length + added.Length];
            Array.Copy(current, next, current.Length);
            for (int i = 0; i < added.Length; i++)
                next[current.Length + i] = new GameEventSubscription(checked(_nextOrdinal++), (TriggerManager.TriggerHandler)added[i]);
            _subscriptions[channel] = next;
        }

        internal void Unsubscribe<T>(TriggerManager.TriggerHandler handler) where T : struct, IGameEvent
        {
            if (handler == null) return;
            string channel = default(T).Channel;
            var current = Snapshot(channel);
            var removed = handler.GetInvocationList();
            // Delegate.Remove removes the LAST matching contiguous invocation subsequence.
            for (int start = current.Length - removed.Length; start >= 0; start--)
            {
                int i = 0;
                while (i < removed.Length && current[start + i].Handler.Equals(removed[i])) i++;
                if (i != removed.Length) continue;
                var next = new GameEventSubscription[current.Length - removed.Length];
                Array.Copy(current, next, start);
                Array.Copy(current, start + removed.Length, next, start, current.Length - start - removed.Length);
                _subscriptions[channel] = next;
                return;
            }
        }

        internal void Raise<T>(T value, IEntity sender = null) where T : struct, IGameEvent => Dispatch(value, sender, null, false);

        /// <summary>
        /// Raises a turn's trigger batch. The dispatch stops once a trigger left a decision pending: the triggers after it
        /// wait for the answer (<see cref="ResumeHeld"/>, called by <c>Game.ResumeHeld</c>) instead of resolving over it.
        /// A dispatch raised while a batch is in progress does not hold.
        /// </summary>
        internal void RaiseBatch<T>(T value) where T : struct, IGameEvent
        {
            if (_batchDepth != 0) { Dispatch(value, null, null, false); return; }
            _batchDepth++;
            try { Dispatch(value, null, null, true); }
            finally { _batchDepth--; }
        }

        /// <summary>The triggers of a batch that wait for the answer to a decision an earlier one left pending.</summary>
        internal bool HasHeld => _held != null;

        /// <summary>Goes on with the triggers a batch is holding; they may stop again at their next decision.</summary>
        internal void ResumeHeld()
        {
            var held = _held;
            if (held == null) return;
            _held = null;
            _batchDepth++;
            try { Invoke(held.Snapshot, held.Next, held.Sender, held.Value, held.Channel, held.HandPhaseStart, null, true); }
            finally { _batchDepth--; }
        }

        private sealed class HeldDispatch
        {
            public IGameEvent Value;
            public string Channel;
            public GameEventSubscription[] Snapshot;
            public int Next;
            public IEntity Sender;
            public int HandPhaseStart;
        }
        private HeldDispatch _held;
        private int _batchDepth;

        internal void RaiseFiltered<T>(T value, Func<GameEventSubscription, bool> filter) where T : struct, IGameEvent =>
            Dispatch(value, null, filter, false);

        private void Dispatch<T>(T value, IEntity sender, Func<GameEventSubscription, bool> filter, bool batch) where T : struct, IGameEvent
        {
            sender = sender ?? value.Sender;
            // Copy-on-write arrays freeze outer invocation; a nested raise reads the current array.
            var snapshot = Snapshot(value.Channel);
            bool heldPhases = value is TurnStartEvent && snapshot.Any(e =>
                e.EntityOwner?.Card.Id == "TIME_876" && e.EntityOwner.Zone == e.EntityOwner.Controller.HandZone ||
                e.EntityOwner is Enchantment a && a.Card.Id == "TIME_876e" && a.Target.Zone == a.Controller.HandZone);
            int Phase(GameEventSubscription entry) => entry.EntityOwner is Enchantment ? 0 :
                entry.EntityOwner?.Zone?.Type == Zone.HAND ? 1 : 0;
            if (heldPhases) snapshot = snapshot.OrderBy(Phase).ThenBy(e => e.EntityOwner?.OrderOfPlay ?? 0).ThenBy(e => e.Ordinal).ToArray();
            int handPhaseStart = heldPhases ? Array.FindIndex(snapshot, e => Phase(e) == 1) : -1;
            Invoke(snapshot, 0, sender, value, value.Channel, handPhaseStart, filter, batch);
        }

        private void Invoke(GameEventSubscription[] snapshot, int first, IEntity sender, IGameEvent value, string channel, int handPhaseStart,
            Func<GameEventSubscription, bool> filter, bool batch = false)
        {
            var trace = Trace;
            var scheduler = sender?.Game?.Resolution;
            if (scheduler == null)
                foreach (var entry in snapshot)
                    if (entry.EntityOwner != null) { scheduler = entry.EntityOwner.Game.Resolution; break; }
            using var frame = scheduler?.Enter(ResolutionKind.Event, sender?.Id ?? 0) ?? default;
            for (int i = first; i < snapshot.Length; i++)
            {
                if (i > 0 && i == handPhaseStart) sender.Game.ProcessTasks();
                if (filter != null && !filter(snapshot[i])) continue;
                var handler = snapshot[i].Handler;
                trace?.Invoke(value, handler, i);
                if (scheduler == null) { handler(sender); continue; }
                var previous = scheduler.BeginCallback(this, snapshot[i], channel, sender);
                bool completed = false;
                try { handler(sender); completed = true; }
                finally { scheduler.EndCallback(previous, completed); }
                // One trigger of the batch left a decision pending (Game.DecisionPending): the ones after it wait for the answer.
                if (batch && i + 1 < snapshot.Length && sender?.Game.DecisionPending == true)
                {
                    _held = new HeldDispatch { Value = value, Channel = channel, Snapshot = snapshot, Next = i + 1, Sender = sender, HandPhaseStart = handPhaseStart };
                    break;
                }
            }
        }

        internal void RestoreCloneSubscriptions(GameEventBus source, Dictionary<object, object> copies, Game game)
        {
            _subscriptions.Clear();
            foreach (var channel in source._subscriptions)
            {
                var entries = new List<GameEventSubscription>(channel.Value.Length);
                foreach (var entry in channel.Value)
                {
                    var handler = TriggerManager.CloneHandlers(entry.Handler, copies, game);
                    if (handler != null) entries.Add(new GameEventSubscription(entry.Ordinal, handler));
                }
                _subscriptions.Add(channel.Key, entries.ToArray());
            }
            // Removed registrations and excluded diagnostics still consumed ordinal identities.
            _nextOrdinal = source._nextOrdinal;
            // A batch the source is holding waits in the copy too, over the copied triggers, from the first one still waiting.
            _held = null;
            if (source._held == null) return;
            var held = new List<GameEventSubscription>(source._held.Snapshot.Length);
            int next = 0;
            for (int i = 0; i < source._held.Snapshot.Length; i++)
            {
                var handler = TriggerManager.CloneHandlers(source._held.Snapshot[i].Handler, copies, game);
                if (handler == null) continue;
                if (i < source._held.Next) next = held.Count + 1;
                held.Add(new GameEventSubscription(source._held.Snapshot[i].Ordinal, handler));
            }
            if (next >= held.Count) return;
            _held = new HeldDispatch {
                Value = source._held.Value, Channel = source._held.Channel, Snapshot = held.ToArray(), Next = next,
                Sender = game.CopyOf(source._held.Sender),
                HandPhaseStart = source._held.HandPhaseStart };
        }
    }
}
