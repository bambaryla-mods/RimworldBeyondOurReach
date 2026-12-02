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
// A cursor that passes near a hidden deposit starts a ping: after a short delay a ring grows around the deposit,
// then shrinks, and the cursor must stay inside it while it shrinks. A deposit lost to a miss is replaced elsewhere,
// so the field never runs out. Time is real seconds, passed in by the tab only while the radar is active.
public sealed class NeutroRadar
{
    public const int MinSize = 250000;
    public const int MaxSize = 500000000;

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

    private const float MaxRing = 0.5f;
    private const float PoorSkillFactor = 0.12f;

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

    public NeutroRadar(float skillLevel)
    {
        SkillLevel = skillLevel;
        for (int i = 0; i < FieldDeposits; i++)
        {
            deposits.Add(NewDeposit(null));
        }
    }

    public float SkillLevel { get; set; }

    public IReadOnlyList<Deposit> Deposits => deposits;

    public bool Pinging => phase != Phase.Idle;

    // Set while the radar is inactive (paused, no power, no scanner). A ping frozen mid-shrink stays frozen until the
    // cursor is back inside its ring, so resuming with the mouse somewhere else does not lose it.
    private bool suspended;

    public bool WaitingForCursor => suspended && phase == Phase.Shrink;

    public void Suspend()
    {
        suspended = true;
    }

    public Vector2 PingCenter => pinged >= 0 ? deposits[pinged].pos : Vector2.zero;

    private float FullRing => pinged >= 0 ? RingRadius(SkillLevel, deposits[pinged].size) : 0f;

    public float CurrentRingRadius => phase switch
    {
        Phase.Grow => FullRing * Mathf.Clamp01(phaseTime / GrowSeconds),
        Phase.Shrink => FullRing * Mathf.Lerp(1f, EndFraction, PingPhase),
        _ => 0f
    };

    // 0..1 across the shrink; 0 before it.
    public float PingPhase => phase == Phase.Shrink ? Mathf.Clamp01(phaseTime / ShrinkSeconds) : 0f;

    public bool Shrinking => phase == Phase.Shrink;

    public int LastFoundSize { get; private set; }

    public Vector2? LastLostPos { get; private set; }

    public float SinceLost { get; private set; } = float.MaxValue;

    // Full ring radius: grows with the scanner's skill (average of Intellectual and Mining, 0..20), shrinks with the
    // deposit's size. A specialist on the smallest deposit gets half the radar; a novice gets about a tenth of that.
    public static float RingRadius(float skillLevel, int size)
    {
        float skillFactor = Mathf.Lerp(PoorSkillFactor, 1f, Mathf.Clamp01(skillLevel / 20f));
        float sizeFactor = 1f / (1f + Mathf.Log10(Mathf.Max(1f, (float)size / MinSize)));
        return MaxRing * skillFactor * sizeFactor;
    }

    // Log scale weighted to the small end: the median is about 1.7 million, the top 500 million.
    public static int RollSize()
    {
        float u = Rand.Value;
        double size = MinSize * System.Math.Pow((double)MaxSize / MinSize, u * u);
        return (int)System.Math.Min(MaxSize, System.Math.Max(MinSize, System.Math.Round(size)));
    }

    public RadarEvent Update(float dt, Vector2? cursor)
    {
        if (suspended)
        {
            if (phase == Phase.Shrink && (cursor == null || Vector2.Distance(cursor.Value, PingCenter) > CurrentRingRadius))
            {
                return RadarEvent.None;
            }
            suspended = false;
        }
        if (SinceLost < float.MaxValue)
        {
            SinceLost += dt;
        }
        switch (phase)
        {
            case Phase.Idle:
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
                        return RadarEvent.PingStarted;
                    }
                }
                return RadarEvent.None;
            case Phase.Delay:
                phaseTime += dt;
                if (phaseTime >= DelaySeconds)
                {
                    phase = Phase.Grow;
                    phaseTime = 0f;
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
                if (cursor == null || Vector2.Distance(cursor.Value, PingCenter) > CurrentRingRadius)
                {
                    LastLostPos = PingCenter;
                    SinceLost = 0f;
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

    private void EndPing()
    {
        phase = Phase.Idle;
        pinged = -1;
        phaseTime = 0f;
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
        if (Mathf.Abs(RingRadius(20f, MinSize) - 0.5f) > 0.001f)
        {
            return "RingRadius(20, min) = " + RingRadius(20f, MinSize);
        }
        if (Mathf.Abs(RingRadius(0f, MinSize) - 0.06f) > 0.001f)
        {
            return "RingRadius(0, min) = " + RingRadius(0f, MinSize);
        }
        if (RingRadius(20f, MaxSize) >= RingRadius(20f, MinSize) / 4f)
        {
            return "RingRadius(20, max) = " + RingRadius(20f, MaxSize);
        }
        NeutroRadar radar = new(20f);
        Deposit target = radar.Deposits[0];
        if (radar.Update(0.01f, target.pos) != RadarEvent.PingStarted)
        {
            return "no ping on a deposit";
        }
        RadarEvent result = RadarEvent.None;
        for (int i = 0; i < 400 && result == RadarEvent.None; i++)
        {
            result = radar.Update(0.01f, target.pos);
        }
        if (result != RadarEvent.Found || radar.LastFoundSize != target.size)
        {
            return "holding still on the deposit gave " + result;
        }
        target = radar.Deposits[1];
        radar.Update(0.01f, target.pos);
        result = RadarEvent.None;
        for (int i = 0; i < 400 && result == RadarEvent.None; i++)
        {
            result = radar.Update(0.01f, null);
        }
        if (result != RadarEvent.Lost || radar.Deposits.Count != FieldDeposits)
        {
            return "leaving the radar gave " + result;
        }
        // Frozen mid-shrink, then resumed with the cursor elsewhere: nothing is lost until the cursor comes back.
        target = radar.Deposits[2];
        radar.Update(0.01f, target.pos);
        for (int i = 0; i < 70 && !radar.Shrinking; i++)
        {
            radar.Update(0.01f, target.pos);
        }
        radar.Suspend();
        for (int i = 0; i < 50; i++)
        {
            if (radar.Update(0.01f, null) != RadarEvent.None || !radar.Shrinking)
            {
                return "a suspended ping ran on without the cursor";
            }
        }
        result = RadarEvent.None;
        for (int i = 0; i < 400 && result == RadarEvent.None; i++)
        {
            result = radar.Update(0.01f, target.pos);
        }
        if (result != RadarEvent.Found)
        {
            return "a resumed ping gave " + result;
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
