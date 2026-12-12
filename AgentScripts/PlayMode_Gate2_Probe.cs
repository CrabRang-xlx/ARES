using System.Text;
using EpochOfWar.Combat;
using EpochOfWar.Core;
using EpochOfWar.Player;
using EpochOfWar.Rendering;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Ephemeral Play Mode probe script (lives outside Assets/).
/// Drives Kingdom16 Hero (112f), NavalArcherVolleyBus, TriremeArcherCrew, DriftingCloudLayer,
/// KingdomWindGustController, and BattlefieldStageDirector during live Play Mode.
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
        sb.Append(" shockwaveSlots=").Append(WaterShockwaveBus.ActiveSlotCount);
        if (camRig != null) sb.Append(" trauma=").Append(camRig.CurrentTrauma.ToString("F2"));
        if (ppc != null) sb.Append(" ppcRef=").Append(ppc.refResolutionX).Append("x").Append(ppc.refResolutionY).Append(" ppu=").Append(ppc.assetsPPU).Append(" zoom=").Append(ppc.pixelRatio);
        if (dir != null) sb.Append(" waterY=").Append(dir.waterLineWorldY.ToString("F2"));
        return sb.ToString();
    }

    public static string TriggerCrescentSlashPeak()
    {
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        var combat = Object.FindAnyObjectByType<HeroCombatController>();
        var anim = Object.FindAnyObjectByType<HeroAnimatorDriver>();
        if (move != null) move.SetSimulatedInput(0f, false, false, false);
        if (combat != null) combat.TriggerComboAttack();
        // Frame 9 (0-based = F10) is the iconic airborne blazing crimson-orange-white crescent cleave!
        if (anim != null) anim.PlayClip(HeroAnimClip.Combo30, false, 9, 15);
        float hx = combat != null ? combat.transform.position.x : 5f;
        WaterShockwaveBus.EmitShockwave(hx + 2.5f, 8.0f, 1.15f);
        UnityEditor.EditorApplication.isPaused = true;
        return "Triggered Kingdom16 Crescent Slash Peak (F10) | " + SnapshotTelemetry();
    }

    public static string UnpauseAndFireNavalVolley()
    {
        UnityEditor.EditorApplication.isPaused = false;
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        var combat = Object.FindAnyObjectByType<HeroCombatController>();
        if (move != null) move.SetSimulatedInput(0f, false, false, false);
        if (combat != null)
        {
            combat.TriggerNavalVolley();
        }
        return "Triggered Hero E/RMB Naval Archer Volley | " + SnapshotTelemetry();
    }

    public static string StartRunEast()
    {
        UnityEditor.EditorApplication.isPaused = false;
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        if (move != null) move.SetSimulatedInput(1f, false, false, false);
        return "Started Running East across 280u Thermopylae Pass | " + SnapshotTelemetry();
    }

    public static string TriggerJumpOntoScaffold()
    {
        UnityEditor.EditorApplication.isPaused = false;
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        if (move != null) move.SetSimulatedInput(0.75f, true, false, false);
        return "Triggered Jump | " + SnapshotTelemetry();
    }

    public static string PauseNow()
    {
        UnityEditor.EditorApplication.isPaused = true;
        return "Paused | " + SnapshotTelemetry();
    }
}
