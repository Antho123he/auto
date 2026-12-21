#!/usr/bin/env dotnet-script
// GenerateAnimations.csx  —  run with:  dotnet script GenerateAnimations.csx
// Generates 1,000+ high-quality procedural branch animation clips into BranchMocapDatabase.json
// Each clip: 30 frames @ 30fps, full left+right hand positions relative to head
//
// Coverage:
//   8 compass directions  × 6 grab styles × ~21 branch indices = ~1,008 clips
//   + 200 "freestyle" variant clips with randomized parameters
//   Total: ~1,200+ clips

#r "nuget: Newtonsoft.Json, 13.0.3"
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

// ─── schema matches plugin.cs MocapClip / MocapFrame exactly ───────────────

class Vec3 { public double x, y, z; }

class MocapFrame
{
    public float TimeOffset;
    public Vec3  HeadPos;
    public Vec3  LookDir;
    public Vec3  LeftHandPos;
    public Vec3  RightHandPos;
    public Vec3  LeftHandRelHead;
    public Vec3  RightHandRelHead;
    public int   NearestBranchIdx;
}

class MocapClip
{
    public string       PlayerName;
    public int          BranchIndex;
    public string       LookDirection;
    public float        Duration;
    public List<MocapFrame> Frames = new();
}

class MocapDatabase { public List<MocapClip> Clips = new(); }

// ─── helpers ────────────────────────────────────────────────────────────────

static Random rng = new Random(42);

static double Lerp(double a, double b, double t) => a + (b - a) * t;
static double SmoothStep(double t) => t * t * (3 - 2 * t);
static double SmootherStep(double t) => t * t * t * (t * (t * 6 - 15) + 10);

static double Ease(double t, double easeIn = 0.2, double easeOut = 0.2)
{
    if (t < easeIn)  return SmoothStep(t / easeIn) * easeIn;
    if (t > 1 - easeOut) return 1 - SmoothStep((1 - t) / easeOut) * easeOut;
    return t;
}

static double Bezier(double t, double p0, double p1, double p2, double p3)
{
    double u = 1 - t;
    return u*u*u*p0 + 3*u*u*t*p1 + 3*u*t*t*p2 + t*t*t*p3;
}

static double Noise(int frame, double freq, double amp, int seed = 0)
    => Math.Sin((frame + seed * 37.3) * freq * 0.31415) * amp
     + Math.Cos((frame + seed * 19.1) * freq * 0.27182) * amp * 0.4;

static Vec3 V(double x, double y, double z) => new Vec3 { x = x, y = y, z = z };
static Vec3 Add(Vec3 a, Vec3 b) => V(a.x + b.x, a.y + b.y, a.z + b.z);
static Vec3 LerpV(Vec3 a, Vec3 b, double t)
    => V(Lerp(a.x, b.x, t), Lerp(a.y, b.y, t), Lerp(a.z, b.z, t));

// ─── direction vectors (8 compass) ──────────────────────────────────────────

static (double dx, double dz, string name)[] Directions = new[]
{
    ( 0.0,  1.0, "Forward"),
    ( 0.7,  0.7, "ForwardRight"),
    ( 1.0,  0.0, "Right"),
    ( 0.7, -0.7, "BackRight"),
    ( 0.0, -1.0, "Back"),
    (-0.7, -0.7, "BackLeft"),
    (-1.0,  0.0, "Left"),
    (-0.7,  0.7, "ForwardLeft"),
};

// ─── grab style definitions ─────────────────────────────────────────────────

struct GrabStyle
{
    public string Name;
    public double ReachArcY0, ReachArcY1, ReachArcY2, ReachArcY3;
    public double ReachFwd;
    public double ArmSpread;
    public double PullPower;
    public double ReleaseArcY;
    public double FreeSwingAmp;
    public double BodyLean;
}

static GrabStyle[] Styles = new GrabStyle[]
{
    new GrabStyle { Name="Standard",
        ReachArcY0=0.0, ReachArcY1=0.35, ReachArcY2=0.25, ReachArcY3=0.05,
        ReachFwd=0.65, ArmSpread=0.22, PullPower=1.0, ReleaseArcY=-0.30,
        FreeSwingAmp=0.28, BodyLean=0.10 },
    new GrabStyle { Name="Lunge",
        ReachArcY0=0.0, ReachArcY1=0.55, ReachArcY2=0.45, ReachArcY3=0.12,
        ReachFwd=0.85, ArmSpread=0.18, PullPower=1.4, ReleaseArcY=-0.45,
        FreeSwingAmp=0.40, BodyLean=0.18 },
    new GrabStyle { Name="Vault",
        ReachArcY0=0.0, ReachArcY1=-0.15, ReachArcY2=-0.10, ReachArcY3=-0.25,
        ReachFwd=0.55, ArmSpread=0.28, PullPower=1.1, ReleaseArcY=0.20,
        FreeSwingAmp=0.22, BodyLean=0.22 },
    new GrabStyle { Name="Underhand",
        ReachArcY0=0.0, ReachArcY1=-0.25, ReachArcY2=0.10, ReachArcY3=0.18,
        ReachFwd=0.60, ArmSpread=0.25, PullPower=0.9, ReleaseArcY=-0.20,
        FreeSwingAmp=0.35, BodyLean=0.08 },
    new GrabStyle { Name="SideSwing",
        ReachArcY0=0.0, ReachArcY1=0.20, ReachArcY2=0.15, ReachArcY3=0.05,
        ReachFwd=0.40, ArmSpread=0.55, PullPower=0.85, ReleaseArcY=-0.25,
        FreeSwingAmp=0.30, BodyLean=0.06 },
    new GrabStyle { Name="PowerSwing",
        ReachArcY0=0.0, ReachArcY1=0.60, ReachArcY2=0.50, ReachArcY3=0.20,
        ReachFwd=0.90, ArmSpread=0.32, PullPower=1.6, ReleaseArcY=-0.55,
        FreeSwingAmp=0.50, BodyLean=0.25 },
};

// ─── clip generator ─────────────────────────────────────────────────────────

const int   FRAMES   = 30;
const float FPS      = 30f;
const float DURATION = FRAMES / FPS;
const double P_REACH_END   = 0.30;
const double P_GRIP_END    = 0.68;
const double P_RELEASE_END = 1.00;

MocapClip GenerateClip(
    int branchIdx, (double dx, double dz, string name) dir,
    GrabStyle style, bool useLeft,
    double heightOffset, double noiseAmp, int variant)
{
    var clip = new MocapClip
    {
        PlayerName    = "Procedural",
        BranchIndex   = branchIdx,
        LookDirection = dir.name,
        Duration      = DURATION,
    };

    double branchX = dir.dx * style.ReachFwd;
    double branchY = heightOffset;
    double branchZ = dir.dz * style.ReachFwd;

    double sideX =  dir.dz;
    double sideZ = -dir.dx;

    double sideSign  = useLeft ? -1.0 : 1.0;
    double spreadX   = sideX * style.ArmSpread * sideSign;
    double spreadZ   = sideZ * style.ArmSpread * sideSign;
    double freeSpreadX = sideX * style.ArmSpread * -sideSign;
    double freeSpreadZ = sideZ * style.ArmSpread * -sideSign;

    Vec3 gripRestStart = V(spreadX * 0.5, -0.35, spreadZ * 0.5 + 0.12);
    Vec3 freeRestStart = V(freeSpreadX * 0.5, -0.35, freeSpreadZ * 0.5 + 0.12);
    Vec3 gripContact   = V(branchX + spreadX, branchY, branchZ + spreadZ);
    Vec3 freeRelease   = V(freeSpreadX * 0.8, -0.38 + style.ReleaseArcY * 0.3, freeSpreadZ * 0.8 + 0.06);
    Vec3 headBase      = V(0, 0, 0);
    Vec3 headGrip      = V(dir.dx * style.BodyLean, 0.04, dir.dz * style.BodyLean);
    Vec3 headRelease   = V(dir.dx * style.BodyLean * 1.4, -0.03, dir.dz * style.BodyLean * 1.4);

    for (int f = 0; f < FRAMES; f++)
    {
        double t    = f / (double)(FRAMES - 1);
        int    seed = branchIdx * 7 + variant * 13 + (useLeft ? 0 : 100);
        double nx   = Noise(f, 2.8, noiseAmp,       seed);
        double ny   = Noise(f, 3.1, noiseAmp * 0.7, seed + 1);
        double nz   = Noise(f, 2.5, noiseAmp * 0.9, seed + 2);

        Vec3 head, leftHand, rightHand;

        if (t <= P_REACH_END)
        {
            double tR  = t / P_REACH_END;
            double tRE = SmootherStep(tR);
            double arcY = Bezier(tR, style.ReachArcY0, style.ReachArcY1, style.ReachArcY2, style.ReachArcY3);

            Vec3 gripHand = V(
                Lerp(gripRestStart.x, gripContact.x, tRE),
                Lerp(gripRestStart.y, gripContact.y, tRE) + arcY * 0.4,
                Lerp(gripRestStart.z, gripContact.z, tRE));

            Vec3 freeHand = V(
                freeSpreadX * (0.5 + tR * 0.2),
                -0.30 - Math.Sin(tR * Math.PI) * 0.06,
                freeSpreadZ * (0.5 + tR * 0.2) + 0.08);

            head      = LerpV(headBase, headGrip, tR * 0.4);
            leftHand  = useLeft ? gripHand : freeHand;
            rightHand = useLeft ? freeHand : gripHand;
        }
        else if (t <= P_GRIP_END)
        {
            double tG  = (t - P_REACH_END) / (P_GRIP_END - P_REACH_END);
            double tGE = SmoothStep(tG);

            Vec3 gripHand = V(gripContact.x + nx * 0.3, gripContact.y + ny * 0.3, gripContact.z + nz * 0.3);

            double swingT   = Math.Sin(tG * Math.PI);
            double fwdSwing = swingT * style.FreeSwingAmp;
            Vec3 freeHand = V(
                freeSpreadX * 0.7 + dir.dx * fwdSwing,
                -0.25 + swingT * 0.15,
                freeSpreadZ * 0.7 + dir.dz * fwdSwing + 0.1);

            head = V(headGrip.x + dir.dx * tGE * style.BodyLean * 0.5,
                     headGrip.y + 0.02,
                     headGrip.z + dir.dz * tGE * style.BodyLean * 0.5);

            leftHand  = useLeft ? gripHand : freeHand;
            rightHand = useLeft ? freeHand : gripHand;
        }
        else
        {
            double tX  = (t - P_GRIP_END) / (P_RELEASE_END - P_GRIP_END);
            double tXE = SmoothStep(tX);

            Vec3 relTarget = V(
                -dir.dx * 0.12 + sideX * style.ArmSpread * 0.5 * sideSign,
                -0.38 + style.ReleaseArcY,
                -dir.dz * 0.12 + sideZ * style.ArmSpread * 0.5 * sideSign);

            Vec3 gripHand = LerpV(gripContact, relTarget, tXE);
            Vec3 nextStart = V(freeSpreadX * 0.6 + dir.dx * 0.25, -0.15, freeSpreadZ * 0.6 + dir.dz * 0.25);
            Vec3 freeHand  = LerpV(freeRelease, nextStart, tXE);
            head = LerpV(headGrip, headRelease, tXE);

            leftHand  = useLeft ? gripHand : freeHand;
            rightHand = useLeft ? freeHand : gripHand;
        }

        head      = Add(head,      V(nx * 0.3, ny * 0.3, nz * 0.3));
        leftHand  = Add(leftHand,  V(nx, ny, nz));
        rightHand = Add(rightHand, V(nx, ny, nz));

        clip.Frames.Add(new MocapFrame
        {
            TimeOffset       = f / FPS,
            HeadPos          = head,
            LookDir          = V(dir.dx, 0, dir.dz),
            LeftHandPos      = leftHand,
            RightHandPos     = rightHand,
            LeftHandRelHead  = leftHand,
            RightHandRelHead = rightHand,
            NearestBranchIdx = branchIdx,
        });
    }
    return clip;
}

// ─── main generation ─────────────────────────────────────────────────────────

var db = new MocapDatabase();
const int BRANCH_COUNT = 21;
double[] Heights = { -0.45, 0.05, 0.55, 1.1 };
double[] Noises  = { 0.012, 0.025, 0.045 };
int count = 0;

Console.WriteLine("Generating systematic clips (8 dir × 6 styles × 2 hands × 21 branches)...");
foreach (var dir in Directions)
    foreach (var style in Styles)
        foreach (bool useLeft in new[] { true, false })
            for (int bi = 0; bi < BRANCH_COUNT; bi++)
            {
                db.Clips.Add(GenerateClip(bi, dir, style, useLeft,
                    Heights[bi % Heights.Length], Noises[bi % Noises.Length], count));
                count++;
            }
Console.WriteLine($"  → {db.Clips.Count} clips");

// ── High-arc showboat ─────────────────────────────────────────────────────────
Console.WriteLine("Generating high-arc variants...");
foreach (var dir in Directions)
    for (int bi = 0; bi < BRANCH_COUNT; bi += 3)
    {
        var s = new GrabStyle { Name="HighArc", ReachArcY0=0, ReachArcY1=0.80, ReachArcY2=0.70, ReachArcY3=0.25,
            ReachFwd=0.75, ArmSpread=0.20, PullPower=1.2, ReleaseArcY=-0.50, FreeSwingAmp=0.45, BodyLean=0.15 };
        db.Clips.Add(GenerateClip(bi, dir, s, true,  0.9, 0.018, count++));
        db.Clips.Add(GenerateClip(bi, dir, s, false, 0.9, 0.018, count++));
    }
Console.WriteLine($"  → {db.Clips.Count} total");

// ── Low vault ─────────────────────────────────────────────────────────────────
Console.WriteLine("Generating low-vault variants...");
foreach (var dir in Directions)
    for (int bi = 0; bi < BRANCH_COUNT; bi += 2)
    {
        var s = new GrabStyle { Name="LowVault", ReachArcY0=0, ReachArcY1=-0.30, ReachArcY2=-0.20, ReachArcY3=-0.35,
            ReachFwd=0.52, ArmSpread=0.30, PullPower=1.0, ReleaseArcY=0.30, FreeSwingAmp=0.22, BodyLean=0.28 };
        db.Clips.Add(GenerateClip(bi, dir, s, true,  -0.6, 0.020, count++));
        db.Clips.Add(GenerateClip(bi, dir, s, false, -0.6, 0.020, count++));
    }
Console.WriteLine($"  → {db.Clips.Count} total");

// ── Speedrun snaps ────────────────────────────────────────────────────────────
Console.WriteLine("Generating speedrun variants...");
foreach (var dir in Directions)
    for (int bi = 0; bi < BRANCH_COUNT; bi += 2)
    {
        var s = new GrabStyle { Name="SpeedRun", ReachArcY0=0, ReachArcY1=0.15, ReachArcY2=0.10, ReachArcY3=0.02,
            ReachFwd=0.70, ArmSpread=0.16, PullPower=1.8, ReleaseArcY=-0.60, FreeSwingAmp=0.55, BodyLean=0.20 };
        db.Clips.Add(GenerateClip(bi, dir, s, true,  0.0, 0.015, count++));
        db.Clips.Add(GenerateClip(bi, dir, s, false, 0.0, 0.015, count++));
    }
Console.WriteLine($"  → {db.Clips.Count} total");

// ── Cross-body cinematic ──────────────────────────────────────────────────────
Console.WriteLine("Generating cross-body variants...");
foreach (var dir in Directions)
    for (int bi = 0; bi < BRANCH_COUNT; bi += 4)
    {
        var s = new GrabStyle { Name="CrossBody", ReachArcY0=0, ReachArcY1=0.40, ReachArcY2=0.30, ReachArcY3=0.10,
            ReachFwd=0.60, ArmSpread=-0.42, PullPower=1.1, ReleaseArcY=-0.35, FreeSwingAmp=0.35, BodyLean=0.12 };
        db.Clips.Add(GenerateClip(bi, dir, s, true,  0.2, 0.022, count++));
        db.Clips.Add(GenerateClip(bi, dir, s, false, 0.2, 0.022, count++));
    }
Console.WriteLine($"  → {db.Clips.Count} total");

// ── 200 freestyles ────────────────────────────────────────────────────────────
Console.WriteLine("Generating 200 freestyle random variants...");
for (int fi = 0; fi < 200; fi++)
{
    var dir = Directions[rng.Next(Directions.Length)];
    int bi  = rng.Next(BRANCH_COUNT);
    var s = new GrabStyle
    {
        Name         = "Freestyle_" + fi,
        ReachArcY0   = 0,
        ReachArcY1   = (rng.NextDouble() - 0.3) * 1.0,
        ReachArcY2   = (rng.NextDouble() - 0.3) * 0.8,
        ReachArcY3   = (rng.NextDouble() - 0.3) * 0.5,
        ReachFwd     = 0.45 + rng.NextDouble() * 0.55,
        ArmSpread    = 0.12 + rng.NextDouble() * 0.45,
        PullPower    = 0.7  + rng.NextDouble() * 1.2,
        ReleaseArcY  = -0.6 + rng.NextDouble() * 0.8,
        FreeSwingAmp = 0.15 + rng.NextDouble() * 0.45,
        BodyLean     = 0.0  + rng.NextDouble() * 0.30,
    };
    db.Clips.Add(GenerateClip(bi, dir, s, rng.Next(2) == 0,
        Heights[rng.Next(Heights.Length)], 0.010 + rng.NextDouble() * 0.050, count++));
}
Console.WriteLine($"  → {db.Clips.Count} total");

// ─── write ────────────────────────────────────────────────────────────────────
string outPath = @"C:\Users\awilk\RiderProjects\ClassLibrary6\BranchMocapDatabase.json";
File.WriteAllText(outPath, JsonConvert.SerializeObject(db, Formatting.Indented));
Console.WriteLine();
Console.WriteLine($"✔  {db.Clips.Count} clips → {outPath}");
Console.WriteLine($"   {new FileInfo(outPath).Length / 1024 / 1024.0:F1} MB");
