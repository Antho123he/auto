using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Newtonsoft.Json;

namespace StupidTemplate.Patches
{
    public struct DiagnosticVector
    {
        public float x, y, z;
        public DiagnosticVector(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:F3},{1:F3},{2:F3})", x, y, z);
    }

    public struct DiagnosticHand
    {
        public bool contact, previousContact, sliding, wood, commandValid, consumed, transfer, placementBlocked, solverBlocked;
        public int collider, beforeCollider;
        public bool beforeContact, beforePrevious, trackingSupport;
        public string surface, material;
        public DiagnosticVector palm, point, normal, requested, command, applied, intent, bodyStep, beforePalm, beforeNormal, trackingOffset;
        public float reach, reachMargin, commandReachMargin;
        public int commands;
    }

    public struct DiagnosticCatch
    {
        public bool planned, swinging, releasing, activeRight, needsReplant;
        public int sourceCollider, catchCollider, wrapPhase;
        public string surface;
        public DiagnosticVector target, point, normal, palm, arrival, launch;
        public float flight, deadlineRemaining, pushElapsed, lostContact, supportElapsed;
    }

    public struct LocomotionSnapshot
    {
        public long sequence;
        public float time, dt, scale;
        public bool active, stroke, climbing, recovering, wallRight, groundNear, groundWood;
        public bool branchesEnabled, wallsEnabled, doubleWallsEnabled, groundEnabled;
        public int frame, blocked, wallCollider, doubleLeft, doubleRight, transitionCollider;
        public float stalled, noTravel, groundDistance, groundSpeed, wallSpeed, scaleSpeed, branchSpeed, armSpeed;
        public string mode, state, notice, scene, events;
        public DiagnosticVector head, rig, gaze, intent, motion, contactMotion;
        public DiagnosticHand left, right;
        public DiagnosticCatch plan;
    }

    /// <summary>Local data only. Capture never performs disk I/O or calls Unity. Detection is heuristic, not a cause verdict.</summary>
    public sealed class LocomotionRecorder : IDisposable
    {
        public const int Schema = 1;
        public const int HistoryCapacity = 1024;
        public const int QueueCapacity = 8;
        public const int ReportCharacterLimit = 131072;
        public const int DefaultTraceBytes = 4 * 1024 * 1024;
        private readonly LocomotionSnapshot[] history = new LocomotionSnapshot[HistoryCapacity];
        private readonly List<LocomotionSnapshot> batch = new List<LocomotionSnapshot>(16);
        private readonly Queue<WriteJob> jobs = new Queue<WriteJob>();
        private readonly object gate = new object();
        private readonly AutoResetEvent signal = new AutoResetEvent(false);
        private readonly Thread writer;
        private readonly string directory, buildId;
        private readonly int traceLimit, retainedReports;
        private readonly Dictionary<string, float> lastEvents = new Dictionary<string, float>();
        private readonly List<string> pendingReasons = new List<string>(8);
        private int headIndex, count, busy, dropped, failedWrites;
        private double lastReportMilliseconds;
        public double LastReportMilliseconds => lastReportMilliseconds;
        private long sequence;
        private bool running, wasActive, stopping, disposed, hasPrevious;
        private float stopAt, nextSample, pendingAt = -1f, pendingUntil, lastSupportedAt = -100f, supportedHeight;
        private float stallStarted = -1f, climbStarted = -1f, climbHeight;
        private LocomotionSnapshot previous;
        private string session = "", previousTransition = "", frameEvents = "";
        private volatile string status = "Ready: automatic recording while B is held";
        private volatile string latestReport = "";
        private volatile string latestPath = "";
        private volatile string lastError = "";

        private sealed class WriteJob
        {
            public string session = "", reason = "";
            public LocomotionSnapshot[] frames = Array.Empty<LocomotionSnapshot>();
            public bool report;
        }

        public LocomotionRecorder(string directory, string buildId, int traceLimitBytes = DefaultTraceBytes, int retainedReports = 12)
        {
            this.directory = Path.GetFullPath(directory);
            this.buildId = Clean(buildId, 100);
            traceLimit = Math.Max(16384, traceLimitBytes);
            this.retainedReports = Math.Max(1, Math.Min(12, retainedReports));
            writer = new Thread(WriterLoop) { IsBackground = true, Name = "AutoBranch local diagnostics" };
            writer.Start();
        }

        public string DirectoryPath => directory;
        public string Status => lastError.Length > 0 ? "I/O ERROR (memory report still available): " + lastError : status;
        public string LatestReport => latestReport;
        public string LatestReportPath => latestPath;
        public int DroppedJobs => Volatile.Read(ref dropped);
        public int FailedWrites => Volatile.Read(ref failedWrites);
        public int BufferedFrames => count;
        public bool NeedsCapture => running;

        private static string Clean(string? text, int max = 160)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text!.Substring(0, Math.Min(text.Length, max)).Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        }
        private static float Dot(DiagnosticVector a, DiagnosticVector b) => a.x * b.x + a.y * b.y + a.z * b.z;
        private static float Horizontal(DiagnosticVector a) => (float)Math.Sqrt(a.x * a.x + a.z * a.z);
        private static float HeadingDot(DiagnosticVector a, DiagnosticVector b)
        {
            float lengths = Horizontal(a) * Horizontal(b);
            return lengths > 0.01f ? (a.x * b.x + a.z * b.z) / lengths : 0f;
        }
        private static DiagnosticVector Difference(DiagnosticVector a, DiagnosticVector b)
            => new DiagnosticVector(a.x - b.x, a.y - b.y, a.z - b.z);
        private static DiagnosticHand CleanHand(DiagnosticHand hand)
        {
            hand.surface = Clean(hand.surface); hand.material = Clean(hand.material, 80); return hand;
        }
        private static string Transition(LocomotionSnapshot s)
            => s.mode + ":" + s.left.collider + ":" + s.left.contact + ":" + s.right.collider + ":" + s.right.contact
                + ":" + s.plan.catchCollider + ":" + s.plan.releasing + ":" + s.recovering + ":" + s.wallRight;

        public void Capture(LocomotionSnapshot sample)
        {
            if (disposed) return;
            if (!running && !sample.active) return;
            if (!running)
            {
                session = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                running = true; hasPrevious = false; headIndex = count = 0;
                nextSample = sample.time; lastEvents.Clear(); previousTransition = "";
                stallStarted = climbStarted = pendingAt = -1f; lastSupportedAt = -100f;
                status = "Recording locally: " + session;
            }
            sample.sequence = ++sequence;
            sample.mode = Clean(sample.mode, 80); sample.state = Clean(sample.state); sample.notice = Clean(sample.notice);
            sample.scene = Clean(sample.scene, 80); sample.events = ""; sample.left = CleanHand(sample.left); sample.right = CleanHand(sample.right);
            sample.plan.surface = Clean(sample.plan.surface);
            history[headIndex] = sample;
            headIndex = (headIndex + 1) % HistoryCapacity;
            count = Math.Min(count + 1, HistoryCapacity);
            frameEvents = "";
            if (sample.active && !wasActive) Event("activation_started", sample.time, false);
            if (!sample.active && wasActive) { stopAt = sample.time + 1f; Event("activation_released", sample.time, false); }
            if (sample.active) stopAt = sample.time + 1f;
            Detect(sample);
            sample.events = frameEvents;
            history[(headIndex - 1 + HistoryCapacity) % HistoryCapacity] = sample;
            string transition = Transition(sample);
            bool changed = transition != previousTransition;
            if (sample.time >= nextSample || changed || frameEvents.Length > 0)
            {
                batch.Add(sample);
                nextSample = sample.time + 0.05f;
                if (batch.Count >= 16) FlushBatch();
            }
            previousTransition = transition;
            if (pendingAt >= 0f && sample.time >= pendingUntil) FinishIncident(sample.time);
            if (!sample.active && sample.time >= stopAt) EndSession("activation_tail_complete", sample.time);
            previous = sample; hasPrevious = true; wasActive = sample.active;
        }

        private void Detect(LocomotionSnapshot s)
        {
            float scale = Math.Max(0.01f, s.scale);
            bool anyContact = s.left.contact || s.right.contact;
            bool elevatedSupport = anyContact && (s.left.wood || s.right.wood || s.wallCollider != 0 || s.doubleLeft != 0);
            if (elevatedSupport) { supportedHeight = s.head.y; lastSupportedAt = s.time; }
            if (hasPrevious && (s.active || wasActive))
            {
                bool stableHeading = HeadingDot(s.intent, previous.intent) > 0.9f && HeadingDot(s.gaze, previous.gaze) > 0.9f;
                float along = Horizontal(s.intent) > 0.1f ? (s.motion.x * s.intent.x + s.motion.z * s.intent.z) / Horizontal(s.intent) : 0f;
                float previousAlong = Horizontal(s.intent) > 0.1f ? (previous.motion.x * s.intent.x + previous.motion.z * s.intent.z) / Horizontal(s.intent) : 0f;
                if (stableHeading && along < -1.5f * scale && previousAlong - along > 1f * scale)
                    Event("suspected_backwards_launch", s.time);
                DiagnosticVector jump = Difference(s.motion, previous.motion);
                if (stableHeading && Horizontal(jump) > 2.5f * scale && Horizontal(s.motion) > 3f * scale
                    && HeadingDot(s.motion, s.intent) < 0.4f && (anyContact || previous.left.contact || previous.right.contact))
                    Event("suspected_sideways_impulse", s.time);
                if (previous.plan.planned && !s.plan.planned && !anyContact && !s.groundNear && s.active)
                    Event("catch_plan_lost_without_contact", s.time);
                bool newGround = s.groundNear && !s.groundWood && !previous.groundNear;
                if (newGround && s.time - lastSupportedAt < 4f && supportedHeight - s.head.y > 0.65f * scale && s.gaze.y > -0.25f)
                    Event("ground_after_elevated_support", s.time);
            }
            if (!anyContact && s.motion.y < -2.5f * scale && s.time - lastSupportedAt < 3f
                && supportedHeight - s.head.y > 0.65f * scale && s.gaze.y > -0.25f)
                Event("suspected_fall_after_support_loss", s.time);
            bool stalled = s.active && s.stroke && anyContact && Dot(s.contactMotion, s.intent) < 0.1f * scale;
            if (!stalled) stallStarted = -1f;
            else if (stallStarted < 0f) stallStarted = s.time;
            else if (s.time - stallStarted >= 0.35f) Event("commanded_contact_stall", s.time);
            if (!(s.active && s.climbing && s.intent.y > 0.35f && anyContact)) climbStarted = -1f;
            else if (climbStarted < 0f) { climbStarted = s.time; climbHeight = s.head.y; }
            else if (s.time - climbStarted >= 0.7f)
            {
                if (s.head.y - climbHeight < 0.05f * scale) Event("scaling_no_height_gain", s.time);
                climbStarted = s.time; climbHeight = s.head.y;
            }
            if (s.blocked > 0 || s.left.placementBlocked || s.right.placementBlocked || s.left.solverBlocked || s.right.solverBlocked)
                Event("safety_guard_replaced_command", s.time);
            if (s.plan.planned && s.plan.deadlineRemaining < -0.05f) Event("catch_deadline_overrun", s.time);
            if (s.dt > 0.05f) Event("long_frame_over_50ms", s.time);
        }

        private void Event(string reason, float time, bool incident = true)
        {
            if (lastEvents.TryGetValue(reason, out float last) && time - last < 3f) return;
            lastEvents[reason] = time;
            if (frameEvents.Length < 500) frameEvents += (frameEvents.Length == 0 ? "" : ",") + reason;
            if (incident)
            {
                if (pendingAt < 0f) { pendingAt = time; pendingUntil = time + 1f; }
                if (pendingReasons.Count < 8) pendingReasons.Add(time.ToString("F3", CultureInfo.InvariantCulture) + " " + reason);
            }
            Enqueue(new WriteJob { session = session, reason = time.ToString("F3", CultureInfo.InvariantCulture) + " " + reason });
        }

        public void Mark(string reason)
        {
            if (disposed || count == 0) { status = "No Auto Branch frames yet: hold B first"; return; }
            FlushBatch();
            Enqueue(new WriteJob { session = session, report = true, reason = "manual: " + Clean(reason, 200) + RecentEvents(), frames = Window(previous.time - 6f) });
        }

        public void RecordException(string exceptionTypeAndStack)
        {
            if (disposed) return;
            FlushBatch();
            Enqueue(new WriteJob { session = session.Length > 0 ? session : "before-first-frame", report = true, reason = "locomotion_exception: " + Clean(exceptionTypeAndStack, 3000), frames = Window(previous.time - 6f) });
        }

        private LocomotionSnapshot[] Window(float from)
        {
            var frames = new List<LocomotionSnapshot>(count);
            int first = (headIndex - count + HistoryCapacity) % HistoryCapacity;
            for (int i = 0; i < count; i++)
            {
                var frame = history[(first + i) % HistoryCapacity];
                if (frame.time >= from) frames.Add(frame);
            }
            return frames.ToArray();
        }
        private void FinishIncident(float time)
        {
            FlushBatch();
            Enqueue(new WriteJob { session = session, report = true, reason = string.Join("; ", pendingReasons), frames = Window(pendingAt - 3f) });
            pendingReasons.Clear(); pendingAt = -1f;
        }
        private void FlushBatch()
        {
            if (batch.Count == 0) return;
            Enqueue(new WriteJob { session = session, frames = batch.ToArray() }); batch.Clear();
        }
        private string RecentEvents()
        {
            var text = new StringBuilder(" | session event times:");
            foreach (var item in lastEvents) text.Append(" ").Append(item.Key).Append('@').Append(item.Value.ToString("F3", CultureInfo.InvariantCulture));
            return text.ToString();
        }
        public void EndSession(string reason, float time)
        {
            if (!running) return;
            if (pendingAt >= 0f) FinishIncident(time);
            FlushBatch();
            Enqueue(new WriteJob { session = session, report = true, reason = Clean(reason) + " (last six seconds; partial post-event context if stopped early)" + RecentEvents(), frames = Window(time - 6f) });
            running = wasActive = false; status = "Saved locally; ready for next B activation";
        }
        private void Enqueue(WriteJob job)
        {
            lock (gate)
            {
                if (stopping) return;
                if (jobs.Count >= QueueCapacity)
                {
                    // Prefer incident reports to routine samples; loss is explicit in every report.
                    if (!job.report) { Interlocked.Increment(ref dropped); return; }
                    jobs.Dequeue(); Interlocked.Increment(ref dropped);
                }
                jobs.Enqueue(job);
                signal.Set();
            }
        }
        public bool WaitForIdle(int milliseconds)
        {
            FlushBatch();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < milliseconds)
            {
                lock (gate) if (jobs.Count == 0 && busy == 0) return true;
                Thread.Sleep(5);
            }
            return false;
        }
        private void WriterLoop()
        {
            StreamWriter? trace = null;
            long traceBytes = 0;
            try
            {
                while (true)
                {
                    WriteJob? job = null;
                    lock (gate)
                    {
                        if (jobs.Count > 0) { job = jobs.Dequeue(); busy = 1; }
                        else if (stopping) break;
                    }
                    if (job == null) { signal.WaitOne(250); continue; }
                    try
                    {
                        var reportWatch = System.Diagnostics.Stopwatch.StartNew();
                        string? report = job.report ? BuildReport(job) : null;
                        if (report != null) lastReportMilliseconds = reportWatch.Elapsed.TotalMilliseconds;
                        if (report != null) latestReport = report; // Clipboard remains useful on write failure.
                        Directory.CreateDirectory(directory);
                        if (report != null)
                        {
                            string name = "incident-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".txt";
                            string path = Path.Combine(directory, name);
                            File.WriteAllText(path, report, new UTF8Encoding(false));
                            File.WriteAllText(Path.Combine(directory, "latest-report.txt"), report, new UTF8Encoding(false));
                            latestPath = path;
                            var files = new DirectoryInfo(directory).GetFiles("incident-*.txt");
                            Array.Sort(files, (a, b) => string.CompareOrdinal(b.Name, a.Name));
                            for (int i = retainedReports; i < files.Length; i++) files[i].Delete();
                        }
                        string line = job.frames.Length == 0 || job.report
                            ? JsonConvert.SerializeObject(new { schema = Schema, kind = job.report ? "report" : "event", session = job.session, build = buildId, message = job.reason, droppedJobs = DroppedJobs }) : "";
                        if (line.Length > 0) WriteTrace(ref trace, ref traceBytes, line);
                        foreach (var frame in job.report ? Array.Empty<LocomotionSnapshot>() : job.frames)
                            WriteTrace(ref trace, ref traceBytes, JsonConvert.SerializeObject(new { schema = Schema, kind = "frame", session = job.session, build = buildId, frame }));
                        trace?.Flush(); lastError = "";
                    }
                    catch (Exception error)
                    {
                        Interlocked.Increment(ref failedWrites);
                        lastError = error.GetType().Name + ": " + Clean(error.Message, 180);
                        try { trace?.Dispose(); } catch (IOException) { }
                        trace = null;
                    }
                    finally { lock (gate) busy = 0; }
                }
            }
            finally
            {
                try { trace?.Dispose(); }
                catch (IOException error) { lastError = error.GetType().Name; Interlocked.Increment(ref failedWrites); }
                signal.Dispose();
            }
        }
        private static void SafeDelete(string path)
        {
            if (!File.Exists(path)) return;
            for (int i = 0; i < 10; i++)
            {
                try
                {
                    File.Delete(path);
                    return;
                }
                catch (IOException)
                {
                    Thread.Sleep(15);
                }
            }
        }
        private static void SafeMove(string src, string dst)
        {
            if (!File.Exists(src)) return;
            for (int i = 0; i < 10; i++)
            {
                try
                {
                    File.Copy(src, dst, true);
                    SafeDelete(src);
                    return;
                }
                catch (IOException)
                {
                    Thread.Sleep(15);
                }
            }
        }
        private void WriteTrace(ref StreamWriter? trace, ref long bytes, string line)
        {
            if (line.Length > 16000) throw new InvalidDataException("Diagnostic line exceeded bounded schema");
            int size = Encoding.UTF8.GetByteCount(line) + 1;
            string path = Path.Combine(directory, "trace.jsonl");
            if (trace == null) { bytes = File.Exists(path) ? new FileInfo(path).Length : 0; }
            if (bytes + size > traceLimit)
            {
                trace?.Dispose(); trace = null;
                string oldest = Path.Combine(directory, "trace.2.jsonl"), middle = Path.Combine(directory, "trace.1.jsonl");
                SafeDelete(oldest);
                SafeMove(middle, oldest);
                SafeMove(path, middle);
                bytes = 0;
            }
            if (trace == null) trace = new StreamWriter(path, true, new UTF8Encoding(false)) { NewLine = "\n" };
            trace.WriteLine(line); bytes += size;
        }
        private string BuildReport(WriteJob job)
        {
            var text = new StringBuilder(32768);
            text.AppendLine("AUTOBRANCH LOCAL FAILURE REPORT v1");
            text.AppendLine("UTC: " + DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) + " | session=" + job.session + " | build=" + buildId);
            text.AppendLine("Observed events: " + job.reason);
            text.AppendLine("Heuristics flag symptoms, NOT proven causes. Natural gravity, intentional releases, gaze changes and external collisions may explain them.");
            text.AppendLine("Local only. No accounts, player names, room codes or network capture. Position/surface names and movement timing are included; review before sharing.");
            text.AppendLine("Capture: every solver result in a 1024-frame ring; report selects ~80 timeline frames plus exact event frames across its window; rolling JSONL ~20Hz plus controller/contact transitions.");
            text.AppendLine("Limits: 3 x " + traceLimit + " byte traces, " + retainedReports + " incident reports + latest; droppedJobs=" + DroppedJobs + "; failedWrites=" + FailedWrites);
            text.AppendLine("Vectors world-space meters, motion m/s, time=unscaled monotonic seconds, deadlineRemaining=scaled game seconds. bodyStep=pre-solver palm minus applied palm, NOT actual body motion.");
            if (job.frames.Length > 0)
            {
                var settings = job.frames[job.frames.Length - 1];
                text.AppendLine(string.Format(CultureInfo.InvariantCulture, "Settings: branches={0} walls={1} doubleWalls={2} ground={3} speeds ground={4:F2} wall={5:F2} scaling={6:F2} branch={7:F2} arm={8:F2}",
                    settings.branchesEnabled, settings.wallsEnabled, settings.doubleWallsEnabled, settings.groundEnabled,
                    settings.groundSpeed, settings.wallSpeed, settings.scaleSpeed, settings.branchSpeed, settings.armSpeed));
            }
            text.AppendLine("Compact timeline uses up to 40 evenly spaced frames + 40 controller/contact/guard transitions (first/last always retained). Full structured frames are in trace*.jsonl.");
            text.AppendLine("Hand flags=C contact/P previous/S sliding/W wood/V valid/U consumed/T transfer/B placement-blocked/G solver-blocked; missing applied is not a zero command.");
            var selected = new SortedSet<int>();
            var essential = new HashSet<int>();
            if (job.frames.Length > 0)
            {
                for (int i = 0; i < Math.Min(40, job.frames.Length); i++) selected.Add(i * (job.frames.Length - 1) / Math.Max(1, Math.Min(40, job.frames.Length) - 1));
                var changes = new List<int>();
                for (int i = 1; i < job.frames.Length; i++)
                {
                    var a = job.frames[i - 1]; var b = job.frames[i];
                    if (Transition(a) != Transition(b) || a.blocked != b.blocked || a.left.placementBlocked != b.left.placementBlocked
                        || a.right.placementBlocked != b.right.placementBlocked || a.left.solverBlocked != b.left.solverBlocked || a.right.solverBlocked != b.right.solverBlocked) changes.Add(i);
                }
                for (int i = 0; i < Math.Min(40, changes.Count); i++) selected.Add(changes[i * (changes.Count - 1) / Math.Max(1, Math.Min(40, changes.Count) - 1)]);
                essential.Add(0); essential.Add(job.frames.Length - 1);
                // Never thin out the exact solver result that triggered a heuristic.
                for (int i = 0; i < job.frames.Length; i++)
                    if (!string.IsNullOrEmpty(job.frames[i].events)) { selected.Add(i); essential.Add(i); }
            }
            var chunks = new SortedDictionary<int, string>();
            foreach (int index in selected)
            {
                var f = job.frames[index];
                var chunk = new StringBuilder(1800);
                chunk.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "t={0:F3} seq={1} frame={2} B={3} dt={4:F4} scale={5:F2} scene={6} mode={7} state={8} notice={9} events={10}",
                    f.time, f.sequence, f.frame, f.active, f.dt, f.scale, f.scene, f.mode, f.state, f.notice, f.events));
                chunk.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    " head={0} rig={1} gaze={2} intent={3} motion={4} solverMotion={5} stroke={6} blocked={7} stall={8:F3} wall={9} pair={10}/{11} recover={12} activeR={13} ground={14}/{15:F2}/wood={16} transition={17} noTravel={18:F3}",
                    f.head, f.rig, f.gaze, f.intent, f.motion, f.contactMotion, f.stroke, f.blocked, f.stalled, f.wallCollider, f.doubleLeft, f.doubleRight, f.recovering, f.wallRight, f.groundNear, f.groundDistance, f.groundWood, f.transitionCollider, f.noTravel));
                AppendHand(chunk, "L", f.left); AppendHand(chunk, "R", f.right);
                chunk.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    " catch planned={0} swing={1} release={2} source={3} dest={4}:{5} target={6} point={7} normal={8} palm={9} arrival={10} launch={11} flight={12:F3} remaining={13:F3} push={14:F3} lost={15:F3} replant={16} wrap={17} support={18:F3}",
                    f.plan.planned, f.plan.swinging, f.plan.releasing, f.plan.sourceCollider, f.plan.catchCollider, f.plan.surface, f.plan.target, f.plan.point, f.plan.normal, f.plan.palm, f.plan.arrival, f.plan.launch, f.plan.flight, f.plan.deadlineRemaining, f.plan.pushElapsed, f.plan.lostContact, f.plan.needsReplant, f.plan.wrapPhase, f.plan.supportElapsed));
                chunks[index] = chunk.ToString();
            }
            int total = text.Length + 200;
            foreach (var chunk in chunks.Values) total += chunk.Length;
            // Thin ordinary frames uniformly, not by cutting off the post-event tail.
            var optional = new List<int>();
            foreach (int index in chunks.Keys) if (!essential.Contains(index)) optional.Add(index);
            while (total > ReportCharacterLimit && optional.Count > 0)
            {
                for (int i = optional.Count - 1; i >= 0 && total > ReportCharacterLimit; i -= 2)
                {
                    int index = optional[i]; total -= chunks[index].Length; chunks.Remove(index); optional.RemoveAt(i);
                }
            }
            foreach (var chunk in chunks.Values) text.Append(chunk);
            text.AppendLine("END REPORT | includedFrames=" + chunks.Count + " | availableFrames=" + job.frames.Length + " | extraThinned=" + (selected.Count - chunks.Count) + " | droppedJobs=" + DroppedJobs);
            if (text.Length > ReportCharacterLimit) return text.ToString(0, ReportCharacterLimit - 100) + "\nREPORT TRUNCATED: too many essential events; see trace*.jsonl.\nEND REPORT\n";
            return text.ToString();
        }
        private static void AppendHand(StringBuilder text, string side, DiagnosticHand h)
        {
            string flags = (h.contact ? "C" : "-") + (h.previousContact ? "P" : "-") + (h.sliding ? "S" : "-") + (h.wood ? "W" : "-")
                + (h.commandValid ? "V" : "-") + (h.consumed ? "U" : "-") + (h.transfer ? "T" : "-") + (h.placementBlocked ? "B" : "-") + (h.solverBlocked ? "G" : "-");
            text.AppendLine(string.Format(CultureInfo.InvariantCulture,
                " {0} {1} collider={2}:{3} material={4} palm={5} hit={6} normal={7} reach={8:F3} margin={9:F3} cmdMargin={10:F3} requests={11} requested={12} guarded={13} applied={14} bodyStep={15} intent={16}",
                side, flags, h.collider, h.surface, h.material, h.palm, h.point, h.normal, h.reach, h.reachMargin, h.commandReachMargin, h.commands,
                h.requested, h.command, h.consumed ? h.applied.ToString() : "n/a", h.consumed ? h.bodyStep.ToString() : "n/a", h.intent));
            if (h.consumed) text.AppendLine("  beforeSolver contact=" + h.beforeContact + " previous=" + h.beforePrevious + " collider=" + h.beforeCollider + " palm=" + h.beforePalm + " normal=" + h.beforeNormal
                + " trackingSupport=" + h.trackingSupport + " rigFollowOffset=" + h.trackingOffset);
        }
        public void Dispose()
        {
            if (disposed) return;
            EndSession("plugin_disabled_or_quit", hasPrevious ? previous.time : 0f);
            FlushBatch(); disposed = true;
            lock (gate) { stopping = true; signal.Set(); }
            // Do not wait on a disk from a locomotion callback. Plugin shutdown can call WaitForIdle first.
        }
    }
}
