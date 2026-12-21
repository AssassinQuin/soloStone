using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Events;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
    public static class FollowRules
    {
        /// <summary>附魔判别的身份形状：跟手授予、脚本数据显示、休眠条件、触发视觉（None 是目录外的普通附魔）。</summary>
        internal enum GrantShape { None, Follow, ScriptData, CardState, TriggerVisual }

        // 目录 enchant-grant-shapes（facts/league/catalogs/）：行 {id, shape, oneTurn?}，谁读、形状语义看
        // Enchantment.GetInstance 的各臂；gift 附魔不进（IS_NIGHTMARE_BONUS tag 已是声明）。shape 串装载即校验。
        private static readonly IReadOnlyDictionary<string, (GrantShape Shape, bool OneTurn)> GrantShapes = LoadGrantShapes();

        private static IReadOnlyDictionary<string, (GrantShape, bool)> LoadGrantShapes()
        {
            var shapes = new Dictionary<string, (GrantShape, bool)>(StringComparer.Ordinal);
            foreach (var row in Loader.Catalogs.Require("enchant-grant-shapes").EnumerateObject())
            {
                if (row.Value.ValueKind != JsonValueKind.Object || !row.Value.TryGetProperty("shape", out var shape))
                    throw new InvalidOperationException("catalogs: enchant-grant-shapes/" + row.Name + " has no shape cell.");
                GrantShape value = shape.GetString() switch
                {
                    "follow" => GrantShape.Follow,
                    "script-data" => GrantShape.ScriptData,
                    "card-state" => GrantShape.CardState,
                    "trigger-visual" => GrantShape.TriggerVisual,
                    _ => throw new InvalidOperationException("catalogs: unknown enchant-grant-shapes shape on " + row.Name + ": " + shape.GetString()),
                };
                bool oneTurn = !row.Value.TryGetProperty("oneTurn", out var flag) || flag.GetBoolean();
                if (!shapes.TryAdd(row.Name, (value, oneTurn)))
                    throw new InvalidOperationException("catalogs: duplicate enchant-grant-shapes row " + row.Name);
            }
            return shapes;
        }

        /// <summary>这张附魔卡的身份形状（目录 enchant-grant-shapes）；不在目录里是 None。</summary>
        internal static GrantShape ShapeOf(Card card) =>
            GrantShapes.TryGetValue(card.Id, out var row) ? row.Shape : GrantShape.None;

        // GetInstance 的 follow 臂只认带「本回合」标记的跟手授予行；DED_002e 走 Grant 入场，缺省行
        // 不带 TAG_ONE_TURN_EFFECT（挂了会改移除时机），两处身份由此分开。
        internal static bool OneTurnFollow(Card card) =>
            GrantShapes.TryGetValue(card.Id, out var row) && row.Shape == GrantShape.Follow && row.OneTurn;

        public static bool IsGrant(Enchantment actor) => IsGrantCard(actor.Card.Id);

        // 跟手授予的机制面（手牌离场/移除时问）：整个 follow 形状都在，含不带「本回合」标记的 DED_002e。
        public static bool IsGrantCard(string id) =>
            GrantShapes.TryGetValue(id, out var row) && row.Shape == GrantShape.Follow;

        internal static void HandExit(IPlayable bearer, bool trade = false)
        {
            var frame = bearer.Game.Resolution.Current;
            bool playing = !trade && frame.Kind == ResolutionKind.PlayCard && frame.SourceId == bearer.Id
                && bearer.Game.CurrentEventData?.EventSource == bearer;
            foreach (var actor in bearer.AppliedEnchantments?.Where(IsGrant).ToArray() ?? Array.Empty<Enchantment>())
                if (!playing) actor.Remove();
        }

        public static void Grant(IPlayable creator, IPlayable recipient, string enchantment)
        {
            if (recipient.Zone != creator.Controller.HandZone) return;
            CardStateBoundary.EnrollAttachments(recipient);
            Generic.AddEnchantmentBlock(creator.Game, Cards.FromId(enchantment), creator, recipient);
        }

        public static void Handoff(IPlayable source, string enchantment, bool pirate = false)
        {
            var c = source.Controller;
            var candidates = c.HandZone.Where(p => p.Cost <= c.RemainingMana
                && (!pirate || p.Card.IsRace(Race.PIRATE))).ToArray();
            if (candidates.Length != 0)
                Grant(source, candidates[c.Game.Random.Next(candidates.Length)], enchantment);
        }

        public static Trigger AfterPlay(ISimpleTask payload) => new Trigger(TriggerType.AFTER_PLAY_CARD) {
            TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
            RemoveAfterTriggered = true,
            SingleTask = payload
        };

        public static void ConfigureGrant(Card card, ISimpleTask payload)
        {
            card.Implemented = true;
            Cards.DeclareLegacyPoolExclusion(card);
            card.CopyHandTrigger = true;
            card.Power = new Enchants.Power { Trigger = AfterPlay(payload) };
        }

        public static readonly ISimpleTask Consume = new CustomTask((g, c, s, t, stack) => ((Enchantment)s).Remove());
    }
}
