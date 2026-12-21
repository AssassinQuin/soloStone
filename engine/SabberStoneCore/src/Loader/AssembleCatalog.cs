using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Loader
{
    /// <summary>Pinned tag-4533 identities; only separately audited recipes enter executable pools.</summary>
    public static class AssembleCatalog
    {
        // 37.0.0.254477 enUS, export SHA256 754a2f91f01122226cf7ab90c1fe7cd7bb4ce029cad4eab61b4e7b9262c5e7e6.
        // 纯数据表在 facts/league/catalogs/assemble.json，维护只动 facts 文件；这里保留类型化访问器，取用方零改动。
        public static readonly IReadOnlyDictionary<string, (int DbfId, string Text)> Entries = LoadEntries();

        private static IReadOnlyDictionary<string, (int DbfId, string Text)> LoadEntries()
        {
            if (!Catalogs.TryGet("assemble", out var element))
                throw new InvalidOperationException("catalogs: assemble is missing from facts/league/catalogs/.");
            var entries = new Dictionary<string, (int DbfId, string Text)>(StringComparer.Ordinal);
            foreach (var row in element.EnumerateObject())
            {
                var cells = row.Value.EnumerateArray(); // 每行两个格子：[dbfId, 原文文本]
                cells.MoveNext();
                int dbfId = cells.Current.GetInt32();
                cells.MoveNext();
                entries[row.Name] = (dbfId, cells.Current.GetString());
            }
            return new System.Collections.ObjectModel.ReadOnlyDictionary<string, (int, string)>(entries);
        }

        // Each payload is a complete non-targeted recipe; its trigger can be exchanged independently.
        // shortcut: remaining catalog entries need audited split recipes before admission.
        private static readonly HashSet<string> Executable = new HashSet<string>(StringComparer.Ordinal) {
            "CORE_EX1_559",
            "CORE_LOOT_413",
            "CORE_EX1_319",
            "CORE_LOOT_013",
            "CORE_EX1_110",
            "CORE_CFM_753",
            "CORE_EX1_007",
            "CORE_DMF_067",
            "CORE_ICC_210",
            "CORE_ICC_407",
            "CORE_WC_701",
            "CORE_AV_337",
            "CORE_UNG_848",
            "CORE_ICC_214",
            "CORE_BAR_310",
            "CORE_EX1_383",
            "CS3_024",
            "CS3_025",
            "TLC_237",
            "TLC_225",
            "EDR_816",
            "TIME_428",
            "TIME_100",
            "TLC_249",
            "TLC_254",
            "TIME_720",
            "TIME_051",
            "CATA_304",
            "CATA_458",
            "CATA_475",
            "CATA_999",
            "CATA_133",
            "CATA_476",
            "JAIL_007",
            "JAIL_513",
            "JAIL_720",
            "JAIL_376",
            "BE_151",
            "BE_207",
            "BE_255",
            "BE_572",
            "BE_861",
            "BE_859",
            "EDR_861",
            "EDR_971",
            "EDR_942",
            "EDR_492",
            "TLC_233",
            "BE_855",
            "EDR_890",
            "CATA_469",
            "JAIL_440",
            "CORE_RLK_657",
        };

        public static string Half(Card card, bool top) => Entries[card.Id].Text.Split('&')[top ? 0 : 1];
        public static string Normalize(string text) => Regex.Replace(
            Regex.Replace(text ?? "", @"<[^>]*>|\[x\]|_", " "), @"\s+", " ").Trim();

        public static bool Supports(Card card) => card != null && card.Implemented && Executable.Contains(card.Id)
            && Entries.TryGetValue(card.Id, out var entry) && entry.DbfId == card.AssetId && Payload(card) != null;

        private static string Header(Card card) => Normalize(Half(card, true));
        public static bool HasBattlecry(Card card) => Header(card).Contains("Battlecry");
        public static bool HasDeathrattle(Card card) => Header(card).Contains("Deathrattle");
        public static bool HasOwnerEnd(Card card) => Header(card).Contains("At the end of your turn,");

        internal static ISimpleTask Payload(Card card) => HasBattlecry(card) ? card.Power?.PowerTask
            : HasDeathrattle(card) ? card.Power?.DeathrattleTask : card.Power?.Trigger?.SingleTask;

        internal static Power ComposePower(Card top, Card bottom)
        {
            var summon = Actions.AssembleRules.SummonCallback(bottom);
            var payload = summon != null ? new CustomTask(summon)
                : Payload(bottom) ?? throw new ArgumentException("Missing split payload.");
            var power = new Power();
            if (HasBattlecry(top)) power.PowerTask = payload;
            if (HasDeathrattle(top)) power.DeathrattleTask = payload;
            if (top.Power.Trigger != null)
            {
                var trigger = top.Power.Trigger;
                power.Trigger = new Trigger(trigger.Type) {
                    TriggerSource = trigger.TriggerSource, TriggerActivation = trigger.TriggerActivation,
                    Condition = trigger.Condition, EitherTurn = trigger.EitherTurn,
                    FastExecution = trigger.FastExecution, RemoveAfterTriggered = trigger.RemoveAfterTriggered,
                    OrderDeathByPlay = trigger.OrderDeathByPlay, SingleTask = payload
                };
            }
            return power;
        }
    }
}
