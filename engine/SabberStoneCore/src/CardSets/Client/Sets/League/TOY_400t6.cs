using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 恶魔变形（TOY_400t6，dbf 102331）：5 费法术「Swap your Hero Power to "Deal 5 damage." After 2 uses,
    /// swap it back.」——换技能版（29.0.0.195635，2024-03-11 重做上线时 5 费）的印刷，希希集初版池之一。
    /// 规则出处（Hearthstone Wiki 的 Metamorphosis 页，2026-12-19 下载原页读过）：补丁记录里这张印刷对应
    /// 「Patch 29.0.0.195635 (2024-03-11): rework back to 5 damage — now reads "Swap your Hero Power to
    /// 'Deal 5 damage.' After 2 uses, swap it back."」（希希集上线时的版本）；现代印制版 BT_429 后来降到
    /// 4 费。2020-2023 年的旧版（战吼打敌方英雄、英雄变身那版）与这张印刷无关。
    /// 规则（页面 Notes 原句）：「Metamorphosis will remember whatever hero power you had before casting the
    /// spell, and will always return to your most recent hero power other than another Demonic Blast.」和
    /// 「Multiple casts of Metamorphosis do not stack. Each cast will only set the hero power back to the first
    /// Demonic Blast with two uses left.」——施放前的技能（实体号）记在换上来的技能实体上（私有标签 32708，
    /// 放逐区也跟着走）；当前技能已经是恶魔冲击时记忆原样带过去、不覆盖；再施放只把技能换成全新两张用的
    /// 恶魔冲击。每用一次换下一张「剩余次数」印刷：两张用完换回记忆里的技能（SwappingHeroPowerRules.Replace
    /// 同一条路：先摘被换技能的触发，ReplaceHeroPower 换实体，再点亮新技能的触发）。
    /// 邪能冲击（Demonic Blast，1 费英雄技能，目标只能是敌方角色：REQ_TARGET_TO_PLAY + REQ_ENEMY_TARGET，
    /// wiki 标签 Targeted）：TOY_400t6p「Deal $5 damage. (Two uses left!)」dbf 102332、TOY_400t6p2
    /// 「(Last use!)」dbf 102333——卡表（cards.en.json）里存在，但 tokens.txt 未列、三份 facts 都没有行，
    /// 引擎注册表里没有（Cards.FromId 返回 null）。补行要走 tokens.txt 重生成（本轮不许动 facts），在这里
    /// 按卡表行同值构造定义：不挂 [LeagueCard]、不进注册表、不进任何池。缺行卡号已按数量上报（四张，
    /// TOY_400t3.cs 的类注释有总账）。构造定义不进注册表，克隆表查不到；对局内克隆按实体复制、Card 是
    /// 引用（Entity 拷贝构造），克隆、录制照常。$5 是英雄技能伤害，走 Generic.DamageCharFunc 的英雄技能
    /// 分支（AV_200p2 同一条路：HeroPowerDamage、HERO_POWER_DOUBLE 照常算）。
    /// </summary>
    internal static class Metamorphosis
    {
        internal const int DbfId = 102331;

        // 施放前的技能实体号记在换上来的技能实体上（32708，和 SW_433 的 32706、REV_377 的 32707 错开）。
        private const GameTag Memory = (GameTag)32708;
        // 这张技能还剩几次（写在构造的卡牌定义里，实体继承、自己递减）。
        private const GameTag UsesLeft = (GameTag)32709;

        private const int BlastDbfId = 102332, BlastLastDbfId = 102333;

        [LeagueCard("TOY_400t6", DbfId, Version = "0d7153c12cf4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask(Metamorphose) };
        }

        // 恶魔轰击的两张印刷（行进了 tokens.txt，2026-12-19 从构造定义转正规登记）：剩两次的 TOY_400t6p、
        // 剩一次的 TOY_400t6p2；UsesLeft 初值随各自的定义走。
        [LeagueCard("TOY_400t6p", BlastDbfId, Version = "17fc0e7d6091")]
        internal static void ConfigureBlast(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Tags[UsesLeft] = 2;
            // 邪能冲击要目标（敌方角色）：生成的 overlay 行不带需求标签，这里声明，Options 才会逐目标列任务。
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                { PlayReq.REQ_ENEMY_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask(Blast) };
        }

        [LeagueCard("TOY_400t6p2", BlastLastDbfId, Version = "6586d2f96113")]
        internal static void ConfigureBlastLast(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Tags[UsesLeft] = 1;
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                { PlayReq.REQ_ENEMY_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask(Blast) };
        }

        // 施放：记住当前的技能（已经是恶魔冲击就带着旧的记忆——「do not stack」），换上全新两张用的恶魔冲击。
        private static void Metamorphose(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var current = controller.Hero.HeroPower;
            bool blastNow = current != null && (current.Card.AssetId == BlastDbfId || current.Card.AssetId == BlastLastDbfId);
            int memory = current != null ? (blastNow ? current[Memory] : current.Id) : 0;
            Swap(controller, source, Cards.FromId("TOY_400t6p"));
            if (controller.Hero.HeroPower != null)
                controller.Hero.HeroPower[Memory] = memory;
        }

        private static void Swap(Controller controller, IEntity source, Card power)
        {
            controller.Hero.HeroPower?.ActivatedTrigger?.Remove();
            new ReplaceHeroPower(power).Process(controller.Game, controller, source, null);
            HeroSwapRules.ActivateHeroPowerTrigger(controller.Hero);
        }

        // 邪能冲击的一下：5 点伤害（英雄技能口径），然后剩一次换「Last use」印刷、用完换回记忆里的技能。
        private static void Blast(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is ICharacter character)
                Generic.DamageCharFunc.Invoke((IPlayable)source, character, 5, false);
            int memory = source[Memory];
            int left = source[UsesLeft] - 1;
            source[UsesLeft] = left;
            if (left > 0)
            {
                Swap(controller, source, Cards.FromId("TOY_400t6p2"));
                if (controller.Hero.HeroPower != null)
                {
                    controller.Hero.HeroPower[Memory] = memory;   // 记忆跟着「Last use」印刷走
                    controller.Hero.HeroPower.IsExhausted = true;   // 这一轮已用掉：换上的印刷本回合同样耗竭
                }
            }
            else if (game.IdEntityDic.TryGetValue(memory, out var original))
                Swap(controller, source, original.Card);
        }

    }
}
