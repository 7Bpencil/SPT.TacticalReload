//
// Copyright (c) 2026 7Bpencil
//
// This source code is licensed under the MIT license found in the
// LICENSE file in the root directory of this source tree.
//

using BepInEx;
using BepInEx.Logging;
using Comfort.Common;
using EFT.AssetsManager;
using EFT.InventoryLogic;
using HarmonyLib;
using SPT.Reflection.Patching;
using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using ReloadInternalMagOperation =
    EFT.Player.FirearmController.AmmoPackReloadInternalOneChamberOperationClass;
    // EFT.Player.FirearmController.AmmoPackReloadInternalBoltOpenOperationClass;
using AmmoPack = AmmoPackReloadingClass;

namespace SevenBoldPencil.TacticalReload;

public class ShotgunData : IDisposable
{
	public RuntimeAnimatorController AnimatorController;
	public string OriginalPatronBonePath;
	public string[] ExtraPatronBoneNames;
	public int[][] PatronIndicesPerReloadType; // note: this must be sorted in ascending order

	public void Dispose() { }
}

public class ShotgunInstanceData : IDisposable
{
	public ShotgunData Data;

	public void Dispose() {	}
}

public class ShotgunReloadData : IDisposable
{
	public ShotgunInstanceData ShotgunInstanceData;
	public ReloadInternalMagOperation Operation;
	public int NextReloadType;

	public void Dispose() {	}
}

[BepInPlugin("7Bpencil.TacticalReload", "7Bpencil.TacticalReload", "1.0.0")]
public class Plugin : BaseUnityPlugin
{
	public static Plugin Instance;

	public ManualLogSource LoggerInstance;

	public Dictionary<string, ShotgunData> Shotguns = new();
	public Dictionary<WeaponPrefab, ShotgunInstanceData> ShotgunInstances = new();
	public Dictionary<FirearmsAnimator, ShotgunReloadData> ShotgunReloads = new();

    private void Awake()
	{
		Instance = this;

		LoggerInstance = Logger;

		new Patch_WeaponPrefab_CacheInternalObjects().Enable();
		new Patch_AssetPoolObject_OnDestroy().Enable();

		new Patch_ReloadInternalMagOperation_Reset().Enable();
		new Patch_ReloadInternalMagOperation_Start().Enable();
		new Patch_ReloadInternalMagOperation_OnShowAmmo().Enable();
		new Patch_ReloadInternalMagOperation_AddAmmoToMag().Enable();
        
        // temporary test patch for fika
        // new Patch_AmmoPackReloadOperation_Start().Enable();

		var assemblyPath = Assembly.GetExecutingAssembly().Location;
        var assemblyDir = Path.GetDirectoryName(assemblyPath);
		{
			var bundleName = "7b_benelli.bundle";
			var controllerPath = "Assets/BundleDumps/weapon_benelli_m3_s90_12g_container/Content/Weapons/m3s90/weapon_benelli_m3_s90_12g.controller";
			var prefabName = "weapon_benelli_m3_s90_12g_model.generated";
			var bundlePath = Path.Combine(assemblyDir, "data", bundleName);
			var bundle = AssetBundle.LoadFromFile(bundlePath);
			Shotguns[prefabName + "(Clone)"] = new()
			{
				AnimatorController = bundle.LoadAsset<RuntimeAnimatorController>(controllerPath),
				OriginalPatronBonePath = "Weapon_root/Weapon_root_anim/weapon/patron_in_weapon",
				ExtraPatronBoneNames =
				[
					"patron_in_weapon_002",
					"patron_in_weapon_003",
					"patron_in_weapon_004",
					"patron_in_weapon_005",
				],
				PatronIndicesPerReloadType =
				[
					[0],
					[0, 1],
					[2, 3, 0, 1],
				]
			};
			bundle.Unload(false);
		}
	}

	public bool AssertEqual(ReloadInternalMagOperation a, ReloadInternalMagOperation b)
	{
		if (a != b)
		{
			Logger.LogError($"Reload operations not equal!");
			return false;
		}
		return true;
	}
}

// temporary test patch for fika
// public class Patch_AmmoPackReloadOperation_Start : ModulePatch
// {
//     protected override MethodBase GetTargetMethod()
//     {
//         return AccessTools.Method(
//             typeof(EFT.Player.FirearmController.AmmoPackReloadOperationClass),
//             nameof(EFT.Player.FirearmController.AmmoPackReloadOperationClass.Start),
//             [typeof(AmmoPack), typeof(Callback)]
//         );
//     }


//     [PatchPrefix]
//     public static void Prefix(object __instance)
//     {
//         var field = AccessTools.Field(
//             __instance.GetType(),
//             "FirearmController_0"
//         );

//         var controller = field?.GetValue(__instance)
//             as EFT.Player.FirearmController;

//         var weaponPrefab = controller == null
//             ? null
//             : (WeaponPrefab)AccessTools.Field(
//                 typeof(EFT.Player.FirearmController),
//                 "weaponPrefab_0"
//             ).GetValue(controller);

//         Plugin.Instance.LoggerInstance.LogInfo(
//             $"[TacticalReload] Parent Start: type={__instance.GetType().FullName}, prefab={weaponPrefab?._objectInstance?.name ?? "null"}"
//         );
//     }
// }

public class Patch_ReloadInternalMagOperation_Reset : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(ReloadInternalMagOperation), nameof(ReloadInternalMagOperation.Reset));
    }

    [PatchPrefix]
    public static void Prefix(ReloadInternalMagOperation __instance)
	{
		// Operations get reused when possible, so we should clean old data too

		if (Plugin.Instance.ShotgunReloads.Remove(__instance.FirearmsAnimator_0, out var reload))
		{
			Plugin.Instance.AssertEqual(__instance, reload.Operation);
			reload.Dispose();
		}
	}
}

public class Patch_ReloadInternalMagOperation_Start : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        var method = AccessTools.Method(
            typeof(ReloadInternalMagOperation),
            nameof(ReloadInternalMagOperation.Start),
            [typeof(AmmoPack), typeof(Callback)]
        );

        // Plugin.Instance.LoggerInstance.LogInfo(
        // $"[TacticalReload] Start target: {method?.DeclaringType?.FullName} :: {method}"
        // );

        return method;
    }

    [PatchPrefix]
    public static void Prefix(ReloadInternalMagOperation __instance, AmmoPack ammoPack)
    {
        var weaponPrefab = (WeaponPrefab)AccessTools.Field(
            typeof(EFT.Player.FirearmController),
            "weaponPrefab_0"
        ).GetValue(__instance.FirearmController_0);

        Plugin.Instance.LoggerInstance.LogInfo(
            $"[TacticalReload] Reload Start: prefab={weaponPrefab?._objectInstance?.name ?? "null"}, instances={Plugin.Instance.ShotgunInstances.Count}"
        );

        if (!Plugin.Instance.ShotgunInstances.TryGetValue(weaponPrefab, out var shotgunInstanceData))
            return;

        Plugin.Instance.ShotgunReloads.Add(__instance.FirearmsAnimator_0, new()
        {
            ShotgunInstanceData = shotgunInstanceData,
            Operation = __instance,
        });

        Plugin.Instance.LoggerInstance.LogInfo(
            "[TacticalReload] Shotgun reload registered"
        );
    }
}

public class Patch_ReloadInternalMagOperation_OnShowAmmo : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        // return AccessTools.Method(typeof(ReloadInternalMagOperation), nameof(ReloadInternalMagOperation.OnShowAmmo));
        var method = AccessTools.Method(
            typeof(EFT.Player.FirearmController.GClass2013),
            "OnShowAmmo",
            [typeof(bool)]
        );

        // Plugin.Instance.LoggerInstance.LogInfo(
        //     $"[TacticalReload] OnShowAmmo target: {method?.DeclaringType?.FullName} :: {method}"
        // );

        return method;
    }

    [PatchPrefix]
    public static void Prefix(ReloadInternalMagOperation __instance)
	{
		// Note, BSG shotgun reload animation always uses the same model of shotgun shell
		// during reload - with which it started, because animation is looped and theres
		// no animation events to switch shell model.
		// So we have to do it ourselves by adding OnShowAmmo event
		// and switching shell model to the next one on it

		if (Plugin.Instance.ShotgunReloads.TryGetValue(__instance.FirearmsAnimator_0, out var reload) && Plugin.Instance.AssertEqual(__instance, reload.Operation))
        {
            var patronIndicesPerReloadType = reload.ShotgunInstanceData.Data.PatronIndicesPerReloadType;
            var currentMasteringLevel = __instance.Player_0.Skills.GetMastering(__instance.Weapon_0.TemplateId)?.Level ?? 0;
            var nextReloadType = GetNextReloadType(__instance, patronIndicesPerReloadType, currentMasteringLevel);
            var patronIndices = patronIndicesPerReloadType[nextReloadType];

            __instance.WeaponManagerClass.DestroyAllPatronsInWeapon();

            for (var i = 0; i < patronIndices.Length; i++)
            {
                var patronIndex = patronIndices[i];
                var patronAmmo = __instance.AmmoPackReloadingClass.GetAmmoToReload(__instance.Int_0 + i);
                __instance.WeaponManagerClass.SetRoundIntoWeapon(patronAmmo, patronIndex);
            }

            __instance.FirearmsAnimator_0.SetMagTypeCurrent(nextReloadType);
            reload.NextReloadType = nextReloadType;
        }
	}

	public static int GetNextReloadType(ReloadInternalMagOperation operation, int[][] patronIndicesPerReloadType, int currentMasteringLevel)
	{
		var availableAmmoCount = operation.AmmoPackReloadingClass.AmmoCount;
        var mag = operation.Weapon_0.GetCurrentMagazine();
        var magFreeSpace = mag.MaxCount - mag.Count;
        var ammoToLoadTotal = Math.Min(magFreeSpace, availableAmmoCount);
        var ammoToLoad = ammoToLoadTotal - operation.Int_0;
		var bestAvailableReloadType = Math.Min(patronIndicesPerReloadType.Length - 1, currentMasteringLevel);
		for (var reloadType = bestAvailableReloadType; reloadType >= 0; reloadType--)
		{
			var patronsCount = patronIndicesPerReloadType[reloadType].Length;
			if (ammoToLoad >= patronsCount)
			{
				return reloadType;
			}
		}
		return 0;
	}
}

public class Patch_ReloadInternalMagOperation_AddAmmoToMag : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(ReloadInternalMagOperation), nameof(ReloadInternalMagOperation.AddAmmoToMag));
    }

    [PatchPrefix]
    public static void Prefix(ReloadInternalMagOperation __instance)
	{
		if (Plugin.Instance.ShotgunReloads.TryGetValue(__instance.FirearmsAnimator_0, out var reload) && Plugin.Instance.AssertEqual(__instance, reload.Operation))
        {
            var patronIndices = reload.ShotgunInstanceData.Data.PatronIndicesPerReloadType[reload.NextReloadType];
            __instance.Int_0 += patronIndices.Length - 1;
        }
	}
}

public class Patch_WeaponPrefab_CacheInternalObjects : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(WeaponPrefab), nameof(WeaponPrefab.CacheInternalObjects));
    }

    [PatchPrefix]
    public static void Prefix(WeaponPrefab __instance, bool ___bool_4)
    {
        if (___bool_4 || !__instance._objectInstance)
            return;

        var name = __instance._objectInstance.name;

        Plugin.Instance.LoggerInstance.LogInfo(
            $"[TacticalReload] CacheInternalObjects: {name}"
        );

        if (!Plugin.Instance.Shotguns.TryGetValue(name, out var shotgunData))
            return;

        Plugin.Instance.LoggerInstance.LogInfo(
            $"[TacticalReload] Shotgun matched: {name}"
        );

        var animator = __instance._objectInstance.GetComponent<Animator>();
        animator.runtimeAnimatorController = shotgunData.AnimatorController;

        var bonesRoot = __instance._objectInstance.transform;
        var originalPatronBone = bonesRoot.Find(shotgunData.OriginalPatronBonePath);
        var patronBonesParent = originalPatronBone.parent;

        foreach (var boneName in shotgunData.ExtraPatronBoneNames)
            GetOrCreateExtraBone(boneName, patronBonesParent, originalPatronBone);

        Plugin.Instance.ShotgunInstances.Add(__instance, new()
        {
            Data = shotgunData,
        });

        Plugin.Instance.LoggerInstance.LogInfo(
            $"[TacticalReload] Shotgun instance registered: {name}"
        );
    }

	public static Transform GetOrCreateExtraBone(string boneName, Transform boneParent, Transform originalBone)
	{
		var boneTransform = boneParent.Find(boneName);
		if (boneTransform)
		{
			return boneTransform;
		}
		else
		{
			var extraBone = new GameObject(boneName);
			var extraBoneTransform = extraBone.transform;
			extraBoneTransform.parent = boneParent;
			extraBoneTransform.localPosition = originalBone.localPosition;
			extraBoneTransform.localRotation = originalBone.localRotation;
			extraBoneTransform.localScale = originalBone.localScale;
			return extraBoneTransform;
		}
	}
}

public class Patch_AssetPoolObject_OnDestroy : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(AssetPoolObject), nameof(AssetPoolObject.OnDestroy));
    }

    [PatchPrefix]
    public static void Prefix(AssetPoolObject __instance)
	{
		if (__instance is not WeaponPrefab weaponPrefab)
		{
			return;
		}
		if (Plugin.Instance.ShotgunInstances.Remove(weaponPrefab, out var shotgunInstanceData))
		{
			shotgunInstanceData.Dispose();
		}
	}
}
