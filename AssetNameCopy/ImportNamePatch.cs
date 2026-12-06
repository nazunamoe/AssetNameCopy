using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Colossal.IO.AssetDatabase;
using Colossal.Localization;
using Game.Prefabs;
using Game.SceneFlow;
using Game.UI.Editor;
using HarmonyLib;

namespace AssetNameCopy
{
    /// <summary>
    /// Editor > Import asset > preset "Existing prefab": the new prefab is a clone of the template, but the
    /// shown name and description (locale entries Assets.NAME[...] and so on) are not copied. This copies them
    /// to the new prefab as locale assets next to it, the same way the inspector saves them.
    /// </summary>
    internal static class ImportNameCopy
    {
        /// <summary>Template of the import that is running now (null for every other preset).</summary>
        internal static PrefabBase Template;

        /// <summary>Prefabs of this import that were already handled (the game may add one more than once).</summary>
        internal static readonly ConditionalWeakTable<PrefabBase, object> Done = new ConditionalWeakTable<PrefabBase, object>();

        private static readonly string[] kKeys =
        {
            "Assets.NAME", "Assets.DESCRIPTION", "Services.NAME", "Services.DESCRIPTION",
            "SubServices.NAME", "Assets.SUB_SERVICE_DESCRIPTION", "Assets.UPGRADE_NAME", "Assets.UPGRADE_DESCRIPTION",
        };

        internal static void Copy(PrefabBase template, PrefabBase prefab)
        {
            var db = prefab.asset?.database;
            if (db == null)
            {
                Mod.log.Warn($"{prefab.name}: no asset yet, name not copied");
                return;
            }

            if (EditorPrefabUtils.GetLocaleAssets(prefab).Any())
            {
                Mod.log.Info($"{prefab.name} has its own name already, not overwritten");
                return;
            }

            var byLocale = new Dictionary<string, LocaleData>();
            foreach (var asset in AssetDatabase.global.GetAssets(default(SearchFilter<LocaleAsset>)))
            {
                var entries = asset.data?.entries;
                if (entries == null)
                {
                    continue;
                }

                foreach (var key in kKeys)
                {
                    if (!entries.TryGetValue($"{key}[{template.name}]", out var text))
                    {
                        continue;
                    }

                    if (!byLocale.TryGetValue(asset.localeId, out var data))
                    {
                        data = new LocaleData(asset.localeId, new Dictionary<string, string>(), new Dictionary<string, int>());
                        byLocale[asset.localeId] = data;
                    }

                    data.entries[$"{key}[{prefab.name}]"] = text;
                }
            }

            if (byLocale.Count == 0)
            {
                Mod.log.Info($"{template.name} has no shown name to copy");
                return;
            }

            var localization = GameManager.instance.localizationManager;
            foreach (var data in byLocale.Values)
            {
                var locale = db.AddAsset<LocaleAsset>(AssetDataPath.Create(prefab.asset.subPath, prefab.asset.name + "_" + data.localeId));
                locale.SetData(data, localization.LocaleIdToSystemLanguage(data.localeId), localization.GetLocalizedName(data.localeId));
                locale.Save();
            }

            Mod.log.Info($"{prefab.name}: copied name and description of {template.name} ({byLocale.Count} languages)");
        }
    }

    [HarmonyPatch]
    internal static class ImportAssetsPatch
    {
        // ImportAssets also exists as a private instance method without parameters: take the public static one.
        private static MethodBase TargetMethod()
        {
            return typeof(AssetImportPanel).GetMethod(nameof(AssetImportPanel.ImportAssets), BindingFlags.Public | BindingFlags.Static);
        }

        private static void Prefix(AssetImportPanel.Preset preset, PrefabBase selectedTemplate)
        {
            ImportNameCopy.Template = preset == AssetImportPanel.Preset.ExistingPrefab ? selectedTemplate : null;
            Mod.log.Info($"import started: preset {preset}, template {(selectedTemplate != null ? selectedTemplate.name : "none")}");
        }

        private static void Postfix(object __result)
        {
            // Clones are made while the import runs; once it is over nothing else should count.
            (__result as Task)?.ContinueWith(_ => ImportNameCopy.Template = null);
        }
    }

    [HarmonyPatch(typeof(PrefabSystem), nameof(PrefabSystem.AddOrUpdatePrefab))]
    internal static class AddPrefabPatch
    {
        private static void Prefix(PrefabSystem __instance, PrefabBase prefab)
        {
            // Only the prefab the import made from the template: same type, not the template itself. This covers a
            // fresh clone and a re-import over an asset that exists already (no clone is made then).
            var template = ImportNameCopy.Template;
            if (prefab == null || template == null || ReferenceEquals(prefab, template) || prefab.GetType() != template.GetType())
            {
                return;
            }

            if (ImportNameCopy.Done.TryGetValue(prefab, out _))
            {
                return;
            }

            ImportNameCopy.Done.Add(prefab, null);
            Mod.log.Info($"prefab added: {prefab.name}, asset {(prefab.asset != null ? prefab.asset.name : "none")}");
            try
            {
                // A prefab the game does not know yet takes the template's name plus _copy, so it cannot clash with
                // the template. One that is registered already keeps its name (renaming it would orphan lookups).
                if (!__instance.TryGetEntity(prefab, out _))
                {
                    var type = prefab.GetType().Name;
                    var name = template.name + "_copy";
                    for (var n = 2; __instance.TryGetPrefab(new PrefabID(type, name), out _); n++)
                    {
                        name = $"{template.name}_copy{n}";
                    }

                    Mod.log.Info($"prefab renamed: {prefab.name} -> {name}");
                    prefab.name = name;
                    if (prefab.asset != null)
                    {
                        // The import saved the asset under the old name a moment ago.
                        prefab.asset.MarkDirty();
                        prefab.asset.Save(force: true);
                    }
                }

                ImportNameCopy.Copy(template, prefab);
            }
            catch (Exception e)
            {
                Mod.log.Error(e, "copying the name failed");
            }
        }
    }
}
