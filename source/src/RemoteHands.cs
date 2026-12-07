using System;
using EFT;
using UnityEngine;

namespace ScopeHandjob
{
    /// <summary>
    /// Hooks that FikaBridge fills in when Fika is installed. Null without Fika, so the rest of the mod never
    /// mentions a Fika type.
    /// </summary>
    internal static class FikaLink
    {
        /// <summary>Tells the other players this hand is going to the variable scope's knob (no state changes).</summary>
        internal static Action<Player, SightModVisualControllers> SendWheelPulse;
    }

    /// <summary>
    /// Another player's hand, in a Fika raid. What reaches us is the scope packet Fika already relays: a changed mode is
    /// a button / lever / flip / knob press, an unchanged one (sent when the other player's hand goes to a zoom knob) is
    /// a wheel zoom. Only the hand moves: the other player's zoom, gun and knob are never touched. One hand at a time
    /// (the driver is a single state machine); your own hand always wins.
    /// </summary>
    internal static partial class HandDriver
    {
        /// <summary>The move in progress is another player's.</summary>
        private static bool remote;

        /// <summary>No IK step for this long = that player is out of view / too far: the held change is applied at once.</summary>
        private const float RemoteStallSeconds = 0.5f;

        /// <summary>Prefix on the observed controller's SetScopeMode: false = held until that player's hand reaches the scope.</summary>
        internal static bool InterceptRemote(Player.FirearmController fc, ScopeState[] states)
        {
            if (Replaying || !Settings.Active || states == null || states.Length == 0) return true;
            try
            {
                Player p = HandsOwner(fc);
                if (p == null || p.IsYourPlayer) return true;
                DropStale();
                if (phase != Phase.Idle)
                {
                    Log("other player: mode change, no hand: hand busy (" + (remote ? "another player's" : "yours") + ", " + phase + ")");
                    return true; // busy (your hand or another one): the change goes through at once, no hand
                }
                EFT.Firearms firearms = FirearmsOf(fc);
                string why = null;
                if (firearms == null || !Alive(p) || !HandFree(p, fc, out why))
                {
                    Log("other player: mode change, no hand: " + (firearms == null ? "no firearms" : !Alive(p) ? "not alive" : why));
                    return true;
                }

                // Unchanged states: that player's wheel zoom. The hand goes to the knob, nothing is switched.
                if (!ChangesAnything(fc, states)) return !BeginRemoteKnob(p, fc, firearms, states);

                foreach (ScopeState state in states)
                {
                    SightModVisualControllers vc = ScopeTargets.ForSight(firearms, state.Id);
                    if (vc == null || vc.SightMod == null)
                    {
                        Log("other player: mode change, no hand: sight " + state.Id + " not found on their gun");
                        continue;
                    }
                    if (!HandForMode(vc, state))
                    {
                        Log("other player: mode change on " + vc.name + ", no hand: nothing to show (no zoom change, no saved pose)");
                        continue;
                    }
                    ScopeTarget t = ScopeTargets.ForMode(vc);
                    if (t == null || !Begin(p, fc, t))
                    {
                        Log("other player: mode change on " + vc.name + ", no hand: " + (t == null ? "no part to reach" : "hand could not start on " + t.Kind + " " + t.Name + " (no pose / no rig / fingers taken)"));
                        return true;
                    }
                    pendingStates = waitForHand ? (ScopeState[])states.Clone() : null;
                    modeDone = !waitForHand;
                    Log($"other player: mode change on {vc.name}: {t.Kind} {t.Name}, hand reaching");
                    return !waitForHand;
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogError(Plugin.LogTag + " other player's hand failed, change applied without it: " + error.Message);
                Stop();
            }
            return true;
        }

        private static bool BeginRemoteKnob(Player p, Player.FirearmController fc, EFT.Firearms firearms, ScopeState[] states)
        {
            foreach (ScopeState state in states)
            {
                SightModVisualControllers vc = ScopeTargets.ForSight(firearms, state.Id);
                ScopeZoomHandler zoom = vc != null ? ScopeTargets.ZoomOf(vc) : null;
                if (zoom == null) continue;
                ScopeTarget t = ScopeTargets.ForKnob(zoom, vc);
                if (t == null || !Begin(p, fc, t)) return false;
                pendingStates = null;
                modeDone = true;
                Log($"other player: zoom on {vc.name}, hand reaching the knob");
                return true;
            }
            return false;
        }

        /// <summary>The held change of another player still has to happen: that scope must end in the mode it was sent in.</summary>
        private static void FlushRemotePending()
        {
            if (!remote || pendingStates == null) return;
            try
            {
                ApplyHeldMode();
            }
            catch (Exception error)
            {
                pendingStates = null;
                Plugin.Log.LogWarning(Plugin.LogTag + " other player's held change could not be applied: " + error.Message);
            }
        }

        /// <summary>Your own hand starts: another player's move gives way (its change is applied at once).</summary>
        private static void PreemptRemote()
        {
            if (!remote || phase == Phase.Idle) return;
            Log("your hand goes first: other player's move dropped");
            Stop();
        }

        /// <summary>Per frame, but only a flag check unless another player's hand is moving.</summary>
        internal static void RemoteWatchdog()
        {
            if (!remote || phase == Phase.Idle || Time.time - lastStepTime <= RemoteStallSeconds) return;
            Log("other player's hand not updated (out of view): stopped, change applied");
            Stop();
        }
    }
}
