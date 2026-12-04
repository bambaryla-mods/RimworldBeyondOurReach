using System.Collections.Generic;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

public enum RadarEvent
{
    None,
    PingStarted,
    Found,
    Lost
}

// The condenser's scanning minigame, without any drawing. Coordinates are normalized: the radar is the unit disc.
// A cursor that passes near a hidden deposit starts a ping: after a short delay a ring appears around the deposit,
// grows, then shrinks while drifting slowly, and the cursor must stay inside it while it shrinks. The ring's size
// depends on the scanner's skill alone, so it says nothing about the deposit. A miss replaces that deposit elsewhere
// and stops the radar to recalibrate. Time is real seconds, passed in by the tab only while the radar is active.
public sealed class NeutroRadar
{
    public const int MinSize = 250000;
    public const int MaxSize = 500000000;

    // Intellectual plus Mining a scanner needs at least.
    public const int MinCombinedSkill = 10;

    private const int FieldDeposits = 6;
    private const float FieldRadius = 0.9f;
    private const float MinSpacing = 0.25f;
    private const float ReplaceAwayFromCursor = 0.3f;
    private const int PlacementTries = 50;

    private const float TriggerRadius = 0.10f;
    private const float DelaySeconds = 0.35f;
    private const float GrowSeconds = 0.25f;
    private const float ShrinkSeconds = 1.25f;
    private const float EndFraction = 0.25f;

    // Full ring: MaxRing for a scanner at 20 in both skills, PoorSkillFactor of that at the minimum (5 in both).
    private const float MaxRing = 0.25f;
    private const float PoorSkillFactor = 0.12f;

    // The ring's centre wanders while it shrinks, turning a little at random: about an eighth of the radar's radius over
    // one shrink, enough to see it move.
    private const float DriftSpeed = 0.10f;
    private const float DriftTurnPerSecond = 2f;
    private const float DriftLimit = 0.95f;

    public const float RecalibrateSeconds = 5f;

    public struct Deposit
    {
        public Vector2 pos;
        public int size;
    }

    private enum Phase
    {
        Idle,
        Delay,
        Grow,
        Shrink
    }

    private readonly List<Deposit> deposits = new();
    private Phase phase;
    private int pinged = -1;
    private float phaseTime;
    private Vector2 drift;
    private float driftAngle;
    private float recalibrateLeft;

    public NeutroRadar(float skillLevel)
    {
        SkillLevel = skillLevel;
        FillField();
    }

    // The average of Intellectual and Mining, 0..20.
    public float SkillLevel { get; set; }

    public IReadOnlyList<Deposit> Deposits => deposits;

    public bool Pinging => phase != Phase.Idle;

    public bool Shrinking => phase == Phase.Shrink;

    public bool Recalibrating => recalibrateLeft > 0f;

    public Vector2 PingCenter => pinged >= 0 ? deposits[pinged].pos + drift : Vector2.zero;

    public float CurrentRingRadius => phase switch
    {
        Phase.Grow => RingRadius(SkillLevel) * Mathf.Clamp01(phaseTime / GrowSeconds),
        Phase.Shrink => RingRadius(SkillLevel) * Mathf.Lerp(1f, EndFraction, Mathf.Clamp01(phaseTime / ShrinkSeconds)),
        _ => 0f
    };

    public int LastFoundSize { get; private set; }

    public Vector2? LastLostPos { get; private set; }

    public float SinceLost { get; private set; } = float.MaxValue;

    // Full ring radius, from the scanner's skill alone: a specialist (20 in both) gets a quarter of the radar, a scanner
    // at the minimum (5 in both) about an eighth of that.
    public static float RingRadius(float skillLevel)
    {
        float minLevel = MinCombinedSkill / 2f;
        float t = Mathf.Clamp01((skillLevel - minLevel) / (20f - minLevel));
        return MaxRing * Mathf.Lerp(PoorSkillFactor, 1f, t);
    }

    // Log scale weighted to the small end: the median is about 1.7 million, the top 500 million.
    public static int RollSize()
    {
        float u = Rand.Value;
        double size = MinSize * System.Math.Pow((double)MaxSize / MinSize, u * u);
        return (int)System.Math.Min(MaxSize, System.Math.Max(MinSize, System.Math.Round(size)));
    }

    // The radar stopped (paused, no power, the scanner left): any ping is cancelled and the hidden deposits move, so a
    // pause can never be used to study a ring. A recalibration in progress carries on afterwards.
    public void Reset()
    {
        EndPing();
        FillField();
    }

    private bool stopped;

    // Called on every frame the radar is not running; resets once per stop.
    public void Stop()
    {
        if (!stopped)
        {
            stopped = true;
            Reset();
        }
    }

    public RadarEvent Update(float dt, Vector2? cursor)
    {
        stopped = false;
        if (SinceLost < float.MaxValue)
        {
            SinceLost += dt;
        }
        switch (phase)
        {
            case Phase.Idle:
                if (recalibrateLeft > 0f)
                {
                    recalibrateLeft -= dt;
                    return RadarEvent.None;
                }
                if (cursor == null)
                {
                    return RadarEvent.None;
                }
                for (int i = 0; i < deposits.Count; i++)
                {
                    if (Vector2.Distance(cursor.Value, deposits[i].pos) <= TriggerRadius)
                    {
                        pinged = i;
                        phase = Phase.Delay;
                        phaseTime = 0f;
                        drift = Vector2.zero;
                        driftAngle = Rand.Range(0f, 2f * Mathf.PI);
                        return RadarEvent.None;
                    }
                }
                return RadarEvent.None;
            case Phase.Delay:
                phaseTime += dt;
                if (phaseTime >= DelaySeconds)
                {
                    phase = Phase.Grow;
                    phaseTime = 0f;
                    return RadarEvent.PingStarted;
                }
                return RadarEvent.None;
            case Phase.Grow:
                phaseTime += dt;
                if (phaseTime >= GrowSeconds)
                {
                    phase = Phase.Shrink;
                    phaseTime = 0f;
                }
                return RadarEvent.None;
            default:
                phaseTime += dt;
                Drift(dt);
                if (cursor == null || Vector2.Distance(cursor.Value, PingCenter) > CurrentRingRadius)
                {
                    LastLostPos = PingCenter;
                    SinceLost = 0f;
                    recalibrateLeft = RecalibrateSeconds;
                    deposits[pinged] = NewDeposit(cursor);
                    EndPing();
                    return RadarEvent.Lost;
                }
                if (phaseTime >= ShrinkSeconds)
                {
                    LastFoundSize = deposits[pinged].size;
                    deposits[pinged] = NewDeposit(cursor);
                    EndPing();
                    return RadarEvent.Found;
                }
                return RadarEvent.None;
        }
    }

    private void Drift(float dt)
    {
        driftAngle += Rand.Range(-DriftTurnPerSecond, DriftTurnPerSecond) * dt;
        drift += new Vector2(Mathf.Cos(driftAngle), Mathf.Sin(driftAngle)) * DriftSpeed * dt;
        Vector2 center = deposits[pinged].pos + drift;
        if (center.magnitude > DriftLimit)
        {
            // Turn back towards the middle rather than leave the radar.
            drift = center.normalized * DriftLimit - deposits[pinged].pos;
            driftAngle += Mathf.PI;
        }
    }

    private void EndPing()
    {
        phase = Phase.Idle;
        pinged = -1;
        phaseTime = 0f;
        drift = Vector2.zero;
    }

    private void FillField()
    {
        deposits.Clear();
        for (int i = 0; i < FieldDeposits; i++)
        {
            deposits.Add(NewDeposit(null));
        }
    }

    // Spread out from the others and, when replacing one, away from the cursor; after too many tries, anywhere.
    private Deposit NewDeposit(Vector2? awayFrom)
    {
        Vector2 pos = Vector2.zero;
        for (int attempt = 0; attempt <= PlacementTries; attempt++)
        {
            pos = Rand.InsideUnitCircle * FieldRadius;
            if (attempt == PlacementTries || Fits(pos, awayFrom))
            {
                break;
            }
        }
        return new Deposit { pos = pos, size = RollSize() };
    }

    private bool Fits(Vector2 pos, Vector2? awayFrom)
    {
        if (awayFrom != null && Vector2.Distance(pos, awayFrom.Value) < ReplaceAwayFromCursor)
        {
            return false;
        }
        foreach (Deposit other in deposits)
        {
            if (Vector2.Distance(pos, other.pos) < MinSpacing)
            {
                return false;
            }
        }
        return true;
    }

    // Runs a ping on the given deposit to its end, with the cursor at follow(radar) each step (null: off the radar).
    private RadarEvent RunPing(Deposit target, System.Func<NeutroRadar, Vector2?> follow)
    {
        Update(0.01f, target.pos);
        RadarEvent result = RadarEvent.None;
        for (int i = 0; i < 400 && result is RadarEvent.None or RadarEvent.PingStarted; i++)
        {
            result = Update(0.01f, Pinging ? follow(this) : target.pos);
        }
        return result;
    }

    public static string SelfCheck()
    {
        for (int i = 0; i < 10000; i++)
        {
            int size = RollSize();
            if (size < MinSize || size > MaxSize)
            {
                return "RollSize out of range: " + size;
            }
        }
        if (Mathf.Abs(RingRadius(20f) - MaxRing) > 0.001f || Mathf.Abs(RingRadius(5f) - MaxRing * PoorSkillFactor) > 0.001f)
        {
            return "RingRadius(20) = " + RingRadius(20f) + ", RingRadius(5) = " + RingRadius(5f);
        }
        if (RingRadius(20f) * EndFraction >= TriggerRadius)
        {
            return "a specialist's closing ring is wider than the trigger, so standing still would win";
        }
        NeutroRadar radar = new(20f);
        Deposit target = radar.Deposits[0];
        RadarEvent result = radar.RunPing(target, r => r.PingCenter);
        if (result != RadarEvent.Found || radar.LastFoundSize != target.size)
        {
            return "following the ring gave " + result;
        }
        result = radar.RunPing(radar.Deposits[1], _ => null);
        if (result != RadarEvent.Lost || radar.Deposits.Count != FieldDeposits || !radar.Recalibrating)
        {
            return "leaving the radar gave " + result + ", recalibrating " + radar.Recalibrating;
        }
        for (int i = 0; i < 100; i++)
        {
            radar.Update(0.01f, radar.Deposits[2].pos);
            if (radar.Pinging)
            {
                return "pinged while recalibrating";
            }
        }
        for (int i = 0; i < 500 && radar.Recalibrating; i++)
        {
            radar.Update(0.01f, null);
        }
        Vector2 before = radar.Deposits[2].pos;
        radar.Update(0.01f, before);
        if (!radar.Pinging)
        {
            return "no ping after recalibrating";
        }
        radar.Reset();
        if (radar.Pinging || radar.Deposits.Count != FieldDeposits || radar.Deposits[2].pos == before)
        {
            return "reset kept the ping or the field";
        }
        return "ok";
    }
}

public static class NeutroRadarDebug
{
    [DebugAction("BOR", "Neutro radar self-check", allowedGameStates = AllowedGameStates.Playing)]
    public static void RunSelfCheck()
    {
        Messages.Message("Neutro radar self-check: " + NeutroRadar.SelfCheck(), MessageTypeDefOf.NeutralEvent, historical: false);
    }
}
