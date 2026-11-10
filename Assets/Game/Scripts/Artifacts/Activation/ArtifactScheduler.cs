using System;
using System.Collections.Generic;

namespace DarkFantasy
{
    public sealed class ArtifactScheduler
    {
        private sealed class Job { public ulong Id; public double Next, Interval; public int Remaining; public Action<ulong, int> Action; public int Tick; }
        private readonly Dictionary<ulong, Job> jobs = new Dictionary<ulong, Job>();
        private ulong nextId = 1;
        public int Count => jobs.Count;
        public event Action<Exception> Failed;
        public ulong Schedule(double due, double interval, int ticks, Action<ulong, int> action)
        {
            if (!ArtifactUseProfile.FiniteNonnegative(due) || !ArtifactUseProfile.FiniteNonnegative(interval) || ticks < 1 || (ticks > 1 && interval == 0) || action == null) throw new ArgumentException("Invalid artifact job");
            var id = nextId++; jobs.Add(id, new Job { Id = id, Next = due, Interval = interval, Remaining = ticks, Action = action }); return id;
        }
        public bool Cancel(ulong id) => jobs.Remove(id);
        public void Clear() => jobs.Clear();
        public void Update(double now, int budget = 64)
        {
            if (!ArtifactUseProfile.FiniteNonnegative(now) || budget < 1) return;
            var due = new List<Job>(jobs.Values); due.Sort((a,b) => { int time = a.Next.CompareTo(b.Next); return time != 0 ? time : a.Id.CompareTo(b.Id); });
            foreach (var job in due)
            {
                while (budget > 0 && jobs.ContainsKey(job.Id) && job.Next <= now)
                {
                    budget--; int tick = job.Tick++; job.Remaining--; job.Next += job.Interval;
                    if (job.Remaining == 0) jobs.Remove(job.Id);
                    try { job.Action(job.Id, tick); }
                    catch (Exception error) { jobs.Remove(job.Id); Failed?.Invoke(error); break; }
                }
                if (budget == 0) break;
            }
        }
    }
}
