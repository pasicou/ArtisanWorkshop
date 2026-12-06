using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private const string ContrabandItemTag = "CONTRABAND_ITEM_TAG";
        private const string ContrabandType = "CONTRABAND";
        private const string ContrabandLevelTag = "CONTRABAND_LEVEL";
        private const string GunFrameTag = "GUN_FRAME_TAG";

        private static readonly MethodBase[] TradePermitRules =
        {
            AccessTools.DeclaredMethod(typeof(PermitHelper), nameof(PermitHelper.SetRestrictedClass)),
            AccessTools.DeclaredMethod(typeof(ContrabandHelper), nameof(ContrabandHelper.GetContrabandLevel)),
            AccessTools.DeclaredMethod(typeof(ContrabandHelper), nameof(ContrabandHelper.InitContrabandItem),
                new[] { typeof(GameItem), typeof(int) }),
            AccessTools.DeclaredMethod(typeof(ContrabandHelper), nameof(ContrabandHelper.RemoveContrabandStatus)),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.IsGameItemType)),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.SetGameItemType)),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.RemoveGameItemType)),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.GetTagReadonly), new[] { typeof(string) }),
            AccessTools.DeclaredMethod(typeof(TagState), nameof(TagState.GetString)),
            AccessTools.DeclaredMethod(typeof(TagState), nameof(TagState.Clone))
        };

        private static bool CanUseTradePermitRules() =>
            AuditedBuyerAssembly && !HasExternalPatches(CreateOwnedItem) && !HasExternalPatches(ApplyPermit) &&
            !HasExternalPatches(PermitCoveredType) && HasUnmodifiedBuyerRules(TradePermitRules);

        private static string ContrabandLevelName(int level) => level switch
        {
            1 => "CONTRABAND_LEVEL_LOW",
            2 => "CONTRABAND_LEVEL_MID",
            3 => "CONTRABAND_LEVEL_HIGH",
            4 => "CONTRABAND_LEVEL_CRITICAL",
            _ => "CONTRABAND_LEVEL_NONE"
        };

        private static int ReadContrabandLevel(string name) => name switch
        {
            "CONTRABAND_LEVEL_LOW" => 1,
            "CONTRABAND_LEVEL_MID" => 2,
            "CONTRABAND_LEVEL_HIGH" => 3,
            "CONTRABAND_LEVEL_CRITICAL" => 4,
            _ => 0
        };

        private static bool HasActiveTradePermit(int level, List<string> types, bool gunFrame)
        {
            var permits = PlayerStore.HasInstance ? PlayerStore.Instance.ActivePermits : null;
            if (permits == null) return false;
            foreach (var permit in permits)
            {
                if (permit.Item2 == level && (types.Contains(permit.Item1) ||
                    (gunFrame && permit.Item1 == "FIREARM"))) return true;
            }
            return false;
        }

        // A sale or buyer probe applies permits at creation and again after restoring saved state.
        private static bool TryProjectTradePermit(SealedEntry entry, BuyerFactorySnapshot snapshot,
            out SealedEntry effective)
        {
            effective = entry;
            bool factoryContraband = snapshot.Tags.IsTag(ContrabandItemTag);
            if (factoryContraband)
            {
                string name = snapshot.Tags.dict.TryGetValue(ContrabandLevelTag, out var levelTag)
                    ? levelTag.GetString() : "";
                if (name == null) return false;
                int factoryLevel = ReadContrabandLevel(name);
                if (HasActiveTradePermit(factoryLevel, snapshot.Types, snapshot.Tags.IsTag(GunFrameTag)))
                {
                    effective = entry.CopyTradeState(entry.ItemTypes ?? snapshot.Types);
                    ApplyTradePermitTags(effective, snapshot, factoryLevel, granted: true, factoryDefaultsOnly: true);
                    if (entry.ItemTypes == null)
                        ApplyTradePermitTypes(effective.ItemTypes, factoryLevel, granted: true);
                }
            }

            bool contraband = HasBuyerTag(effective, snapshot, ContrabandItemTag);
            int level = entry.ContrabandLevel;
            if (entry.ExactState && contraband)
            {
                var saved = FindSavedBuyerTag(effective, ContrabandLevelTag);
                string name = saved != null
                    ? (saved.Removed ? "" : saved.StringValue)
                    : (!effective.FullTags && snapshot.Tags.dict.TryGetValue(ContrabandLevelTag, out var tag)
                        ? tag.GetString() : "");
                if (name == null) return false;
                level = ReadContrabandLevel(name);
            }
            else if (!entry.ExactState && level > 0)
            {
                // Legacy saves apply their compact status after the saved tag differences.
                if (level > 4) return false;
                if (effective == entry) effective = entry.CopyTradeState(entry.ItemTypes ?? snapshot.Types);
                ApplyTradePermitTags(effective, snapshot, level, granted: false);
                if (!effective.ItemTypes.Contains(ContrabandType)) effective.ItemTypes.Add(ContrabandType);
                contraband = true;
            }

            bool clearContraband = contraband && (level > 0
                ? HasActiveTradePermit(level, effective.ItemTypes ?? snapshot.Types,
                    HasBuyerTag(effective, snapshot, GunFrameTag))
                : !entry.ExactState);
            if (clearContraband)
            {
                if (effective == entry) effective = entry.CopyTradeState(entry.ItemTypes ?? snapshot.Types);
                ApplyTradePermitTags(effective, snapshot, level, granted: true);
                ApplyTradePermitTypes(effective.ItemTypes, level, granted: true);
            }
            return true;
        }

        private static void ApplyTradePermitTypes(List<string> types, int level, bool granted)
        {
            string restricted = RestrictedTagForLevel(level);
            string removed = granted ? ContrabandType : restricted;
            string added = granted ? restricted : ContrabandType;
            if (removed != null) types.Remove(removed);
            if (added != null && !types.Contains(added)) types.Add(added);
        }

        private static void ApplyTradePermitTags(SealedEntry entry, BuyerFactorySnapshot snapshot, int level,
            bool granted, bool factoryDefaultsOnly = false, bool revoked = false)
        {
            SetTradePermitTag(entry, snapshot, ContrabandItemTag, !granted, factoryDefaultsOnly);
            SetTradePermitTag(entry, snapshot, ContrabandType, !granted, factoryDefaultsOnly);
            SetTradePermitTag(entry, snapshot, ContrabandLevelTag, !granted, factoryDefaultsOnly,
                ContrabandLevelName(granted ? 0 : level), granted ? (int?)null : level);
            string restricted = RestrictedTagForLevel(level);
            if (restricted != null && (granted || revoked))
                SetTradePermitTag(entry, snapshot, restricted, granted, factoryDefaultsOnly);
        }

        private static void SetTradePermitTag(SealedEntry entry, BuyerFactorySnapshot snapshot, string key,
            bool enabled, bool factoryDefaultsOnly, string name = null, int? level = null)
        {
            var saved = FindSavedBuyerTag(entry, key);
            if (factoryDefaultsOnly && (entry.FullTags || saved != null)) return;
            var next = saved;
            if (saved == null || saved.Removed)
            {
                var tags = snapshot?.Tags;
                next = saved == null && !entry.FullTags && tags != null && tags.dict.TryGetValue(key, out var tag)
                    ? CaptureTag(key, tag)
                    : new SealedTag { Key = key, Identifier = key, Display = TagSystem.StringToDisplayString(key), StringValue = "" };
            }
            else
            {
                next = saved.CopyForPermit();
            }
            next.Enabled = enabled;
            if (name != null) next.StringValue = name;
            if (level.HasValue) next.IntValue = level.Value;
            entry.Tags ??= new List<SealedTag>();
            if (saved == null) entry.Tags.Add(next);
            else entry.Tags[entry.Tags.LastIndexOf(saved)] = next;
        }

        internal sealed partial class SealedEntry
        {
            internal SealedEntry CopyTradeState(List<string> types)
            {
                var entry = (SealedEntry)MemberwiseClone();
                entry.Tags = Tags == null ? null : new List<SealedTag>(Tags);
                entry.ItemTypes = new List<string>(types);
                return entry;
            }
        }

        internal sealed partial class SealedTag
        {
            internal SealedTag CopyForPermit() => (SealedTag)MemberwiseClone();
        }
    }
}
