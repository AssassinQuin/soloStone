// 开局、光环和历史显示前的卡牌回调。EffectModules 绑定静态方法，不持有任一局的实体。
using System;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    internal sealed class CardLifecycleRules
    {
        /// <summary>创建起始牌组实体之后、洗牌之前执行构筑效果。</summary>
        internal readonly Action<Game> PrepareDecks;
        /// <summary>回合切换和显示刷新都需要更新英雄技能。</summary>
        internal readonly Action<Controller> RefreshPower;
        /// <summary>光环更新后重新计算冻结条件。</summary>
        internal readonly Action<Game> RefreshFreeze;
        /// <summary>回合结束时判定是否继续冻结。</summary>
        internal readonly Func<Minion, bool> HoldFreeze;
        private readonly Action<Controller> _refreshHand;
        private readonly Action<Controller> _refreshHero;

        internal CardLifecycleRules(Action<Game> prepareDecks, Action<Controller> refreshPower,
            Action<Controller> refreshHand, Action<Controller> refreshHero, Action<Game> refreshFreeze,
            Func<Minion, bool> holdFreeze)
        {
            PrepareDecks = prepareDecks;
            RefreshPower = refreshPower;
            _refreshHand = refreshHand;
            _refreshHero = refreshHero;
            RefreshFreeze = refreshFreeze;
            HoldFreeze = holdFreeze;
        }

        /// <summary>双方完成同一阶段再推进下一阶段，保持原有回调次序。</summary>
        internal void RefreshBeforeDisplays(Game game)
        {
            RefreshPower(game.Player1);
            RefreshPower(game.Player2);
            _refreshHand(game.Player1);
            _refreshHand(game.Player2);
            BasicHeroPowerRules.RefreshPortals(game.Player1);
            BasicHeroPowerRules.RefreshPortals(game.Player2);
            _refreshHero(game.Player1);
            _refreshHero(game.Player2);
        }
    }
}
