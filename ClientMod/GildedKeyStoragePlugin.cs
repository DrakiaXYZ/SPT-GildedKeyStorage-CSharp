using BepInEx;
using BepInEx.Unity.IL2CPP;
using DrakiaXYZ.GildedKeyStorage.ClientMod.VersionChecker;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppMicrosoft.Extensions.Logging;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;
using UnityEngine.UI;

namespace DrakiaXYZ.GildedKeyStorage.ClientMod
{
    [BepInPlugin("xyz.drakia.gildedkeystorage", "DrakiaXYZ-GildedKeyStorage", "2.2.0")]
    [BepInDependency("com.sptushonka.core", "~5.0.0")]
    public class GildedKeyStoragePlugin : BasePlugin
    {
        public override void Load()
        {
            if (!TarkovVersion.CheckEftVersion(Log, MetadataHelper.GetMetadata(this), Config))
            {
                return;
            }

            new HideSpecialSlotGrids().Enable();
            new LoggerBonePatch().Enable();
            new MissingSlotViewPatch().Enable();
            new KeychainWindowWidthPatch().Enable();
            ModulePatch.Summarise("GildedKeyStorage");
        }
    }

    public class HideSpecialSlotGrids : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(GeneratedGridsView), nameof(GeneratedGridsView.Show));
        }

        [PatchPrefix]
        private static bool PatchPrefix(GeneratedGridsView __instance, CompoundItem compoundItem)
        {
            // The item is in the special slot, and we're drawing the inventory UI based on the parent, skip showing the grids
            if (compoundItem.CurrentAddress.IsSpecialSlotAddress() && __instance.transform.parent.name.StartsWith("SpecialSlot"))
            {
                return false;
            }

            return true;
        }
    }

    public class LoggerBonePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // LogError is inlined into ObjectsFactory.AttachMods, which logs the missing bone, so patch the method it ends up calling
            return AccessTools.DeclaredMethod(
                typeof(ObjectsFactory.PoolLogger),
                nameof(ObjectsFactory.PoolLogger.Log),
                new[] { typeof(LogLevel), typeof(string), typeof(Il2CppReferenceArray<Il2CppSystem.Object>) });
        }

        [PatchPrefix]
        private static bool PatchPrefix(string format)
        {
            // If the log starts with "bone mod_mount_", skip it, this is a Gilded "error"
            return format == null || !format.StartsWith("bone mod_mount_", StringComparison.Ordinal);
        }
    }

    public class MissingSlotViewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(ContainerCollectionView), nameof(ContainerCollectionView.GetViewForSlot));
        }

        [PatchPrefix]
        private static bool PatchPrefix(ContainerCollectionView __instance, IContainer container, ref ContainerCollectionView.SlotView __result)
        {
            // This is called a lot, so check for the bone first, that way the slot name is only read when the bone is missing
            if (container == null || __instance.ContainerBones.ContainsKey(container))
            {
                return true;
            }

            if (container.ID?.StartsWith("mod_mount_", StringComparison.Ordinal) != true)
            {
                return true;
            }

            // The original logs the missing bone and then returns null, so only the log is lost
            __result = null;
            return false;
        }
    }

    // Open the inspect window for the keychains wide enough for 12 slots per row, instead of 10
    public class KeychainWindowWidthPatch : ModulePatch
    {
        private const float WindowWidth = 875f;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.DeclaredMethod(typeof(InfoWindow), nameof(InfoWindow.Show));
        }

        [PatchPrefix]
        private static void PatchPrefix(InfoWindow __instance, ItemContext itemContext)
        {
            if (!IsKeychain(itemContext?.Item?.StringTemplateId))
            {
                return;
            }

            // This is the value the game changes when the window is resized by hand. Each window is a new copy, so nothing needs to be restored
            var layout = __instance.GetComponent<LayoutElement>();
            if (layout != null)
            {
                layout.preferredWidth = WindowWidth;
            }
        }

        // These need to match the IDs in the server's cases.json
        private static bool IsKeychain(string templateId)
        {
            return templateId is "661cb372e5eb56290da76c3e" // Golden Keychain Mk. I
                or "661cb3743bf00d3d145518b3" // Golden Keychain Mk. II
                or "661cb376b16226f648eb0cdc"; // Golden Keychain Mk. III
        }
    }
}
