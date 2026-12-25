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
    /// 纳瑞安·柔想（VAC_420，dbf 106713）：4 费 4/4 侏儒传说随从。
    /// 卡面文本「战吼：获取两张预知命运。预知命运为你牌库顶的牌的复制。」。
    /// 规则出处（Hearthstone Wiki 的 Narain Soothfancy 页，2026-12-20 下载原页读过，Notes 原句）：
    /// 「The Fortunes dynamically update themselves whenever the top card of the player's deck is changed,
    /// e.g. due to drawing a card or shuffling the deck.」——预知命运（VAC_420t，dbf 111584，0 费法术
    /// HIDE_COST）随牌库顶的变化实时变形（VAC_420e1，「Transforming into the top card of your deck」）。
    /// 读法（声明的近似）：引擎没有「牌库顶变化」的实时挂钩（抽牌、洗牌、置换、削顶都要追），这里实现
    /// 功能核心：战吼按当时的牌库顶各造一张实体复制进手——拿到的两张就是「打出去等于牌库顶那张」的牌，
    /// 之后牌库顶变了不追（不实时变形）。预知命运记号牌（VAC_420t/e1）同样不造（行落地后再补保真层）。
    /// 牌库为空时一张也没有。复制的口径照幻觉药水（Entity.FromCard 新实体，记 CREATOR），
    /// 进手走 Generic.AddHandPhase（手牌满烧掉）。
    /// </summary>
    internal static class NarainSoothfancy
    {
        private const int FortuneCount = 2;

        [LeagueCard("VAC_420", 106713, Version = "f0501e189894")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(GetFortunes) };
        }

        private static void GetFortunes(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.DeckZone.Count == 0) return;
            Card top = controller.DeckZone.TopCard.Card;
            var creator = (IPlayable)source;
            for (int i = 0; i < FortuneCount; i++)
            {
                var copy = Entity.FromCard(controller, top,
                    new EntityData { [GameTag.CREATOR] = creator.Id, [GameTag.DISPLAYED_CREATOR] = creator.Id },
                    controller.SetasideZone);
                Generic.AddHandPhase(controller, copy);
            }
        }
    }
}
