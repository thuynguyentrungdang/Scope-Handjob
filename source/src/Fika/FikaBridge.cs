#if FIKA
using System;
using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using Fika.Core.Main.ClientClasses.HandsControllers;
using Fika.Core.Main.ObservedClasses.HandsControllers;
using Fika.Core.Main.Players;
using Fika.Core.Networking.Packets.FirearmController.SubPackets;
using Fika.Core.Networking.LiteNetLib;
using HarmonyLib;

namespace ScopeHandjob
{
    /// <summary>
    /// Fika sync for the hand, with no new packet: it rides on the scope packet Fika already sends and relays.
    /// Own player: Fika's SetScopeMode override sends the packet before the game's base method runs, so the mod hooks
    /// the override itself (a held or ignored press then sends nothing). A wheel zoom sends the sight's unchanged states,
    /// which the other side reads as "hand to the knob". Other players: their controller's SetScopeMode is held until the
    /// hand arrives. The headless host only relays packets, so it needs none of this. Not game-tested.
    /// </summary>
    internal static class FikaBridge
    {
        internal static void Install(Harmony harmony)
        {
            Type[] args = { typeof(ScopeState[]) };
            MethodBase local = AccessTools.Method(typeof(FikaClientFirearmController), nameof(FikaClientFirearmController.SetScopeMode), args);
            MethodBase observed = AccessTools.Method(typeof(ObservedFirearmController), nameof(ObservedFirearmController.SetScopeMode), args);
            if (local == null || observed == null) throw new MissingMethodException("Fika SetScopeMode not found (Fika changed?)");

            harmony.Patch(local,
                prefix: new HarmonyMethod(typeof(Patches), nameof(Patches.InterceptLocal)),
                postfix: new HarmonyMethod(typeof(Patches), nameof(Patches.SetScopeModePostfix)));
            harmony.Patch(observed, prefix: new HarmonyMethod(typeof(Patches), nameof(Patches.InterceptObserved)));

            // Only now: the base hook steps aside for Fika's controller, which the override hook covers.
            FikaLink.SendWheelPulse = SendWheelPulse;
            FikaLink.IsFikaLocal = IsFikaLocal;
        }

        private static bool IsFikaLocal(Player.FirearmController fc) => fc is FikaClientFirearmController;

        private static void SendWheelPulse(Player p, SightModVisualControllers owner)
        {
            var fika = p as FikaPlayer;
            if (fika == null || fika.PacketSender == null || fika.PacketSender.NetworkManager == null) return;
            SightComponent sight = owner != null ? owner.SightMod : null;
            if (sight == null || sight.Item == null || sight.ScopesCount <= 0) return;

            // The same states the game builds for a key press, with the modes left as they are.
            int count = sight.ScopesCount;
            int[] modes = sight.ScopesSelectedModes;
            int[] calibration = sight.ScopesCurrentCalibPointIndexes;
            var states = new ScopeState[count];
            for (int i = 0; i < count; i++)
            {
                states[i] = new ScopeState
                {
                    Id = sight.Item.Id,
                    ScopeIndexInsideSight = i,
                    ScopeMode = modes != null && modes.Length == count ? modes[i] : 0,
                    ScopeCalibrationIndex = calibration != null && calibration.Length == count ? calibration[i] : 0
                };
            }
            var packet = new ScopeStatesPacket(count, states);
            fika.PacketSender.NetworkManager.SendFirearmPacket(in packet, fika.NetId, DeliveryMethod.ReliableOrdered, true);
        }
    }
}
#endif
