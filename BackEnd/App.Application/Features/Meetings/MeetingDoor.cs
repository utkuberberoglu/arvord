namespace App.Application.Features.Meetings
{
    /// <summary>Where a person stands at a meeting's door: not there, waiting, let in, or turned away.</summary>
    public enum DoorState
    {
        None,
        Waiting,
        LetIn,
        TurnedAway
    }

    /// <summary>
    /// The meetings' doors (user decision 2026-10-27): whether a meeting is locked, who is knocking, who was let in or
    /// turned away. A locked meeting lets nobody in by its link alone - they knock and a host lets them in (one setting:
    /// lock and waiting room are the same). Kept in this server's memory only: a meeting does not outlive the media
    /// server, and when it starts again every meeting is closed (MeetingService.ResetAsync) - so nothing is stored.
    /// </summary>
    public sealed class MeetingDoor
    {
        private readonly object gate = new();
        private readonly Dictionary<Guid, Door> doors = new();

        private sealed class Door
        {
            public bool Locked;
            public readonly Dictionary<Guid, DateTime> Knocking = new();
            public readonly HashSet<Guid> LetIn = new();
            public readonly HashSet<Guid> TurnedAway = new();
        }

        public bool IsLocked(Guid meetingId)
        {
            lock (gate)
                return doors.TryGetValue(meetingId, out var door) && door.Locked;
        }

        /// <summary>Locks the meeting.</summary>
        public void Lock(Guid meetingId)
        {
            lock (gate)
                DoorOf(meetingId).Locked = true;
        }

        /// <summary>Opens the meeting: whoever was knocking is let in - they are returned, to be told.</summary>
        public List<Guid> Unlock(Guid meetingId)
        {
            lock (gate)
            {
                if (!doors.TryGetValue(meetingId, out var door))
                    return [];
                door.Locked = false;
                var waiting = door.Knocking.Keys.ToList();
                foreach (var userId in waiting)
                    door.LetIn.Add(userId);
                door.Knocking.Clear();
                return waiting;
            }
        }

        /// <summary>The person asks to come in (asking again after being turned away too).</summary>
        public void Knock(Guid meetingId, Guid userId)
        {
            lock (gate)
            {
                var door = DoorOf(meetingId);
                door.TurnedAway.Remove(userId);
                door.Knocking.TryAdd(userId, DateTime.UtcNow);
            }
        }

        /// <summary>The person stops asking (they closed the door themselves); false: they were not knocking.</summary>
        public bool StopKnocking(Guid meetingId, Guid userId)
        {
            lock (gate)
                return doors.TryGetValue(meetingId, out var door) && door.Knocking.Remove(userId);
        }

        /// <summary>A host lets the person in (false: they were not knocking).</summary>
        public bool LetIn(Guid meetingId, Guid userId)
        {
            lock (gate)
            {
                if (!doors.TryGetValue(meetingId, out var door) || !door.Knocking.Remove(userId))
                    return false;
                door.LetIn.Add(userId);
                return true;
            }
        }

        /// <summary>A host turns the person away (false: they were not knocking).</summary>
        public bool TurnAway(Guid meetingId, Guid userId)
        {
            lock (gate)
            {
                if (!doors.TryGetValue(meetingId, out var door) || !door.Knocking.Remove(userId))
                    return false;
                door.TurnedAway.Add(userId);
                return true;
            }
        }

        public DoorState StateOf(Guid meetingId, Guid userId)
        {
            lock (gate)
            {
                if (!doors.TryGetValue(meetingId, out var door))
                    return DoorState.None;
                return door.Knocking.ContainsKey(userId) ? DoorState.Waiting
                    : door.LetIn.Contains(userId) ? DoorState.LetIn
                    : door.TurnedAway.Contains(userId) ? DoorState.TurnedAway
                    : DoorState.None;
            }
        }

        /// <summary>Who is knocking, the first first.</summary>
        public List<Guid> KnockingAt(Guid meetingId)
        {
            lock (gate)
                return doors.TryGetValue(meetingId, out var door)
                    ? door.Knocking.OrderBy(k => k.Value).Select(k => k.Key).ToList()
                    : [];
        }

        /// <summary>The meeting ended: its door goes.</summary>
        public void Forget(Guid meetingId)
        {
            lock (gate)
                doors.Remove(meetingId);
        }

        /// <summary>Every meeting was closed (the media server started again).</summary>
        public void ForgetAll()
        {
            lock (gate)
                doors.Clear();
        }

        private Door DoorOf(Guid meetingId)
        {
            if (!doors.TryGetValue(meetingId, out var door))
                doors[meetingId] = door = new Door();
            return door;
        }
    }
}
