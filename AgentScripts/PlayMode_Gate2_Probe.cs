using System.Text;
using EpochOfWar.Core;
using EpochOfWar.Player;
using EpochOfWar.Rendering;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Ephemeral Play Mode probe script (lives outside Assets/).
/// Drives HeroMovementController, HeroCombatController, and BattlefieldStageDirector
/// deterministically during live Play Mode and reports real engine telemetry.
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
            sb.Append(" spritesLoaded=").Append(
                (anim.idleFrames?.Length ?? 0) + (anim.runFrames?.Length ?? 0) +
                (anim.dashAttackFrames?.Length ?? 0) + (anim.jumpFrames?.Length ?? 0) +
                (anim.jumpAttackFrames?.Length ?? 0) + (anim.combo30Frames?.Length ?? 0));
        }
        sb.Append(" shockwaveSlots=").Append(WaterShockwaveBus.ActiveSlotCount);
        if (camRig != null) sb.Append(" trauma=").Append(camRig.CurrentTrauma.ToString("F2"));
        if (ppc != null) sb.Append(" ppcRef=").Append(ppc.refResolutionX).Append("x").Append(ppc.refResolutionY).Append(" ppu=").Append(ppc.assetsPPU).Append(" zoom=").Append(ppc.pixelRatio);
        if (dir != null) sb.Append(" waterY=").Append(dir.waterLineWorldY.ToString("F2"));
        return sb.ToString();
    }

    public static string StartRunAndSalvo()
    {
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        var dir = Object.FindAnyObjectByType<BattlefieldStageDirector>();
        if (move != null) move.SetSimulatedInput(1f, false, false, false);
        if (dir != null) dir.TriggerDemoVolleyNow();
        return "Triggered Run + Naval Salvo | " + SnapshotTelemetry();
    }

    public static string TriggerDashAndCombo()
    {
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        var combat = Object.FindAnyObjectByType<HeroCombatController>();
        var anim = Object.FindAnyObjectByType<HeroAnimatorDriver>();
        if (move != null) move.SetSimulatedInput(0f, false, false, false);
        if (combat != null) combat.TriggerDashAttack();
        if (anim != null) anim.PlayClip(HeroAnimClip.DashAttack, false, 6, 11);
        var dir = Object.FindAnyObjectByType<BattlefieldStageDirector>();
        if (dir != null) dir.TriggerDemoVolleyNow();
        UnityEditor.EditorApplication.isPaused = true;
        return "Triggered DashAttack Peak (Paused Frame 6) + Salvo | " + SnapshotTelemetry();
    }

    public static string TriggerComboClimax()
    {
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        var combat = Object.FindAnyObjectByType<HeroCombatController>();
        var anim = Object.FindAnyObjectByType<HeroAnimatorDriver>();
        if (move != null) move.SetSimulatedInput(0f, false, false, false);
        if (combat != null) combat.TriggerComboAttack();
        if (anim != null) anim.PlayClip(HeroAnimClip.Combo30, false, 23, 29);
        float hx = combat != null ? combat.transform.position.x : 5f;
        WaterShockwaveBus.EmitShockwave(hx + 2.5f, 8.5f, 1.3f);
        WaterShockwaveBus.RaiseHeavyImpact(0.55f, Vector2.right);
        UnityEditor.EditorApplication.isPaused = true;
        return "Triggered Combo30 Finisher (Paused Frame 23) + Shockwave | " + SnapshotTelemetry();
    }

    public static string StartJump()
    {
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        if (move != null) move.SetSimulatedInput(0.4f, true, false, false);
        return "Triggered Jump | " + SnapshotTelemetry();
    }

    public static string TriggerPlungeAndBurst()
    {
        var move = Object.FindAnyObjectByType<HeroMovementController>();
        var combat = Object.FindAnyObjectByType<HeroCombatController>();
        if (move != null) move.SetSimulatedInput(0f, false, false, false);
        if (combat != null) combat.TriggerJumpAttack();
        // Also emit a crisp coastal shockwave burst right beneath the hero's plunge impact zone
        float hx = combat != null ? combat.transform.position.x : 4f;
        WaterShockwaveBus.EmitShockwave(hx, 8.5f, 1.25f);
        WaterShockwaveBus.EmitShockwave(hx + 6.5f, 9.0f, 1.10f);
        return "Triggered Plunge + Water Shockwave | " + SnapshotTelemetry();
    }
}
