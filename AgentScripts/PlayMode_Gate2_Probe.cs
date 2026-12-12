using System.Text;
using EpochOfWar.Combat;
using EpochOfWar.Core;
using EpochOfWar.Player;
using EpochOfWar.Rendering;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Ephemeral Play Mode probe script (lives outside Assets/).
/// Verifies Overhauled Living Thermopylae Stage: idle vista, jump-apex anti-clipping test,
/// enlarged 1.4x Trireme + 128x48 deck archers + bright ivory-core fire arrows, and Screen 2 fortress scroll.
/// </summary>
public static class PlayMode_Gate2_Probe
{
    public static string SnapshotTelemetry()
    {
        var hero = Object.FindAnyObjectByType<HeroCombatController>();
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        var anim = Object.FindAnyObjectByType<HeroAnimatorDriver>();
        var camRig = Object.FindAnyObjectByType<PixelSafeCameraRig>();
        var ppc = Object.FindAnyObjectByType<PixelPerfectCamera>();
        var dir = Object.FindAnyObjectByType<BattlefieldStageDirector>();
        var wind = Object.FindAnyObjectByType<KingdomWindGustController>();
        var clouds = Object.FindAnyObjectByType<DriftingCloudLayer>();
        var crews = Object.FindObjectsByType<TriremeArcherCrew>();
        var loops = Object.FindObjectsByType<AnimatedSpriteLoop2D>();

        int totalArrowsFired = 0;
        int firingCrews = 0;
        foreach (var c in crews)
        {
            totalArrowsFired += c.ArrowsFiredCount;
            if (c.IsFiringVolley) firingCrews++;
        }

        var sb = new StringBuilder();
        sb.Append("frame=").Append(Time.frameCount);
        sb.Append(" time=").Append(Time.time.ToString("F2"));
        if (hero != null)
        {
            sb.Append(" heroPos=(").Append(hero.transform.position.x.ToString("F2")).Append(",").Append(hero.transform.position.y.ToString("F2")).Append(")");
            sb.Append(" combatState=").Append(hero.CurrentState);
        }
        if (move != null) sb.Append(" grounded=").Append(move.IsGrounded);
        if (anim != null)
        {
            sb.Append(" clip=").Append(anim.CurrentClip);
            sb.Append(" animFrame=").Append(anim.CurrentFrameIndex);
            sb.Append(" totalFrames=").Append(anim.TotalLoadedFrameCount);
        }
        sb.Append(" volleysReq=").Append(NavalArcherVolleyBus.TotalVolleysRequested);
        sb.Append(" crews=").Append(crews.Length).Append("(firing=").Append(firingCrews).Append(",arrows=").Append(totalArrowsFired).Append(")");
        sb.Append(" animLoops=").Append(loops.Length);
        if (wind != null) sb.Append(" windGust=").Append(wind.CurrentGustStrength.ToString("F2"));
        if (clouds != null && clouds.transform.childCount > 0) sb.Append(" cloud0X=").Append(clouds.transform.GetChild(0).localPosition.x.ToString("F2"));
        if (camRig != null) sb.Append(" camY=").Append(camRig.transform.position.y.ToString("F2"));
        if (ppc != null) sb.Append(" ppcRef=").Append(ppc.refResolutionX).Append("x").Append(ppc.refResolutionY).Append(" ppu=").Append(ppc.assetsPPU);
        if (dir != null) sb.Append(" waterY=").Append(dir.waterLineWorldY.ToString("F2"));
        return sb.ToString();
    }

    public static string JumpToApexStressTest()
    {
        UnityEditor.EditorApplication.isPaused = false;
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        if (move != null) move.SetSimulatedInput(0.35f, true, false, false);
        return "Triggered Jump Apex Stress Test | " + SnapshotTelemetry();
    }

    public static string FireNavalVolleyNow()
    {
        UnityEditor.EditorApplication.isPaused = false;
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        var combat = Object.FindAnyObjectByType<HeroCombatController>();
        if (move != null) move.SetSimulatedInput(0f, false, false, false);
        if (combat != null) combat.TriggerNavalVolley();
        return "Triggered Naval Volley | " + SnapshotTelemetry();
    }

    public static string StandUnderScaffoldLadder()
    {
        UnityEditor.EditorApplication.isPaused = false;
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        if (move != null)
        {
            move.transform.position = new Vector3(44.2f, 0.08f, 0f);
            move.SetSimulatedInput(0f, false, false, false);
        }
        return "Standing directly beside Screen 2 124px Timber Scaffold Ladder | " + SnapshotTelemetry();
    }

    public static string TeleportToScreen2BattlementAndFireLeft()
    {
        UnityEditor.EditorApplication.isPaused = false;
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        if (move != null)
        {
            // Battlement spans x=46..64 at y=+2.0. Place at x=50.0, face left for 1 brief tick, then stop ON the +2u wall!
            move.transform.position = new Vector3(50.0f, 2.08f, 0f);
            move.SetSimulatedInput(-0.08f, false, false, false);
        }
        return "Moved hero to Screen 2 elevated battlement (x=50.0, y=2.08) facing left | " + SnapshotTelemetry();
    }

    public static string FireElevatedLeftVolleyNow()
    {
        UnityEditor.EditorApplication.isPaused = false;
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        var combat = Object.FindAnyObjectByType<HeroCombatController>();
        if (move != null)
        {
            move.transform.position = new Vector3(48.0f, 2.02f, 0f);
            move.SetSimulatedInput(0f, false, false, false);
        }
        if (combat != null) combat.TriggerNavalVolley();
        Time.timeScale = 0.14f;
        return "Fired elevated left Naval Volley (slow-mo 0.14x for deterministic capture) | " + SnapshotTelemetry();
    }

    public static string ResetTimeScale()
    {
        Time.timeScale = 1f;
        return "TimeScale=1.0 | " + SnapshotTelemetry();
    }

    public static string ArmPauseWhenArrowsDescendBelowHero()
    {
        var watcher = new GameObject("ArrowDescentPauseWatcher");
        watcher.AddComponent<ArrowDescentWatcher>();
        return "Armed ArrowDescentWatcher (pauses Play Mode when descending arrows arrive at x=33..46 below y<1.25)";
    }

    public static string ReportActiveArrows()
    {
        var arrows = Object.FindObjectsByType<FireArrowProjectile>();
        var sb = new StringBuilder();
        sb.Append("activeArrows=").Append(arrows.Length);
        for (int i = 0; i < arrows.Length; i++)
        {
            var p = arrows[i].transform.position;
            sb.Append(" [").Append(i).Append(":(").Append(p.x.ToString("F2")).Append(",").Append(p.y.ToString("F2")).Append(")]");
        }
        return sb.ToString() + " | " + SnapshotTelemetry();
    }

    private sealed class ArrowDescentWatcher : MonoBehaviour
    {
        private void LateUpdate()
        {
            var arrows = Object.FindObjectsByType<FireArrowProjectile>();
            int landedLow = 0;
            foreach (var a in arrows)
            {
                var p = a.transform.position;
                // Only count arrows inside the target landing corridor (x=33..46) descending below battlement height y=+2u!
                if (p.x >= 33f && p.x <= 46f && p.y <= 1.25f && p.y >= -0.15f)
                    landedLow++;
            }
            if (landedLow >= 1)
            {
                UnityEditor.EditorApplication.isPaused = true;
                Destroy(gameObject);
            }
        }
    }

    public static string TeleportToScreen2BattlementAndJump()
    {
        UnityEditor.EditorApplication.isPaused = false;
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        if (move != null)
        {
            move.transform.position = new Vector3(44.5f, 2.2f, 0f);
            move.SetSimulatedInput(0.4f, true, false, false);
        }
        return "Moved to Screen 2 Solid-Foundation Scaffold & Battlement | " + SnapshotTelemetry();
    }

    public static string PauseAtCurrentFrame()
    {
        UnityEditor.EditorApplication.isPaused = true;
        return "Paused | " + SnapshotTelemetry();
    }
}
