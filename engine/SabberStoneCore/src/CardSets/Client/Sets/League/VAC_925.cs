// 伞降咒符（VAC_925）单卡行为文件：回合开始触发召唤两个 1/1 冲锋海盗（VAC_925t 运行时构造+注册面登记）。
// 挂钩点：LeagueCardAttribute 自动登记；快照安全走 Cards.DeclareRuntimeDefinition。
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 伞降咒符（VAC_925，dbf 106582）：2 费邪能法术（恶魔猎手，度假岛）。
    /// 「在你的下个回合开始时，召唤两个1/1并具有<b>冲锋</b>的海盗。」
    /// 咒符打法照 league 里已有的三张咒符（时间咒符 SigilOfTime、沉默咒符 SigilOfSilence）：
    /// 施放时当场激活一个回合开始触发（RemoveAfterTriggered，只响一次），到我方下个回合开始时召唤。
    /// 召唤走引擎的 SummonTask（满场时停下，有几个空位召几个）。
    /// 代币「1/1 并具有冲锋的海盗」（VAC_925t）：HearthstoneJSON 无此卡（tokens.txt 生成不了行），
    /// 按卡扎库斯药水/恶魔兽的构造定义配方在本文件里造（见 BuildToken 的注释），Configure 期经
    /// Cards.DeclareRuntimeDefinition 登进卡表：快照按 FromId 短路、ContinuationRegistry 构造遍历可达，
    /// 召唤时经 <see cref="Entity.FromCard"/> 直接建实体。构造在登记时一次做齐，不留在第一次召唤的半路。
    /// 规则来源：hearthstone.wiki.gg 的 Sigil of Skydiving 词条：没有 Rulings/Notes 节；
    /// 31.2.2 从三只削到两只，与卡面「两个」一致。
    /// </summary>
    internal static class SigilOfSkydiving
    {
        /// <summary>构造代币的卡牌 ID（卡表无行；官方代币名无从核对，名字是构造占位）。</summary>
        internal const string TokenId = "VAC_925t";

        [LeagueCard("VAC_925", 106582, Version = "72388fa50b91")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 代币登记进卡表（facts 无行，Cards.DeclareRuntimeDefinition）：快照按 FromId 短路、注册表
            // 构造遍历可达——dbf 0 使 FromAssetId 永远查不到它，随机池按 Collectible=0 也收不进。
            Cards.DeclareRuntimeDefinition(Token = BuildToken());
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                new Trigger(TriggerType.TURN_START) {
                    RemoveAfterTriggered = true,
                    SingleTask = new SummonTask(SummonSide.DEFAULT, Token, amount: 2)
                }.Activate((IPlayable)s, asAncillary: ((IPlayable)s).ActivatedTrigger != null);
            }) };
        }

        /// <summary>构造代币，登记时建好、全程只建一次（Card 是引用，对局克隆按实体复制、携带它的
        /// 克隆与录制照常——初版池 TOY_400t3 的第二刀同一条注释）。dbf 给 0：FromAssetId 永远查不到它。</summary>
        internal static Card Token { get; private set; }

        // 配方照卡扎库斯药水（GeneratedDefinitionRules.Build）与恶魔兽（Card.CreateZombeastCard 的
        // eventReward 路）：模板取卡表现有的 1/1 海盗（CAP_105t，1/1、突袭、不可收集），整数标签从
        // 模板走，换掉突袭（791）、职业（199→恶魔猎手 14）与扩展包（183→度假岛 1905），加上冲锋
        // （197=CHARGE），名字和文本作字符串标签连同 preserveText 传给构造器（药水同一条）；出牌条件、
        // 洗牌序列（entourage）、引用标签（refTags）照模板拷，Power 给空（白板，非空）。
        private static Card BuildToken()
        {
            var template = Cards.FromId(PatchesThePilot.PirateId);
            // 整数标签合成一份再转 Tag 数组（药水同一条）：字典覆盖、不重键。
            var tags = new Dictionary<GameTag, int>(template.Tags);
            tags.Remove(GameTag.RUSH);
            tags[GameTag.CHARGE] = 1;
            tags[GameTag.CLASS] = (int)CardClass.DEMONHUNTER;
            tags[GameTag.CARD_SET] = 1905;
            var raw = tags.Select(p => new Tag(p.Key, p.Value)).Concat(new[] {
                new Tag(GameTag.CARDNAME, "Sky Pirate"),
                new Tag(GameTag.CARDTEXT, "<b>Charge</b>")
            }).ToArray();
            var card = new Card(TokenId, 0, raw, new Dictionary<PlayReq, int>(template.PlayRequirements),
                template.Entourage.ToArray(), template.RefTags.Select(p => new Tag(p.Key, p.Value)).ToArray(),
                preserveText: true);
            card.Power = new Power();
            card.Implemented = true;
            return card;
        }
    }
}
