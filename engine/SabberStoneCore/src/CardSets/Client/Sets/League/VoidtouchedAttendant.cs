using SabberStoneCore.Auras;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 虚触侍从（SW_446）：「双方英雄受到的所有伤害提高一点。」
    /// 位置和上游「受到的所有伤害提高一点 / 翻倍」的随从（CATA_208、TIME_060）相同：受伤前的那一下（PREDAMAGE）
    /// 把这一击的伤害加 1，原本是 0 的伤害不加。PREDAMAGE 触发器只认「所属者的英雄」，一个随从挂不到对方的英雄上，
    /// 所以用一个小光环在两个英雄上各挂一个附属触发器（不占英雄自己的触发器位置）：随从进战场时挂上，
    /// 被沉默或离开战场时摘掉，换了英雄（英雄实体变了）跟着换。
    /// 近似：引擎在受伤前那一下看到的已经是扣掉护甲的部分，护甲全吸收的那一击不加这 1 点（真实游戏里护甲也多掉 1）。
    /// </summary>
    internal static class VoidtouchedAttendant
    {
        internal const int DbfId = 64429;

        private static readonly Trigger ExtraDamage = new Trigger(TriggerType.PREDAMAGE) {
            TriggerSource = TriggerSource.HERO,
            Condition = new SelfCondition(p => p.Game.CurrentEventData.EventNumber > 0),
            FastExecution = true,
            SingleTask = new CustomTask((g, c, s, t, stack) => {
                g.CurrentEventData.EventNumber = DamageArithmetic.Add(g.CurrentEventData.EventNumber, 1);
            })
        };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 958a500293ae）。
        [LeagueCard("SW_446", 64429, Version = "958a500293ae")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new BothHeroes() };
        }

        /// <summary>在所属随从的控制者和对面的英雄上各挂一个 ExtraDamage；写法同上游卡片文件里的自写光环。</summary>
        private sealed class BothHeroes : IAura
        {
            private IPlayable _owner;
            private Trigger _mine, _theirs;

            // 快照注册表扫卡牌定义图时从这一字段走到 ExtraDamage（和它里面的任务委托），
            // 挂起状态存快照、读回来才对得上同一个委托；运行时实例里的触发器共用模板的同一个任务。
            internal readonly Trigger Template = ExtraDamage;

            public IPlayable Owner => _owner;

            public void Activate(IPlayable owner)
            {
                var instance = new BothHeroes { _owner = owner };
                owner.OngoingEffect = instance;
                owner.Game.Auras.Add(instance);
                instance.Update();
            }

            public void Update()
            {
                if (_owner.Zone?.Type != Zone.PLAY || _owner is Minion silenced && silenced.IsSilenced)
                {
                    Remove();
                    return;
                }
                Hero mine = _owner.Controller.Hero, theirs = _owner.Controller.Opponent.Hero;
                if (_mine != null && _mine.IsActive && _mine.SourceId == mine.Id
                    && _theirs != null && _theirs.IsActive && _theirs.SourceId == theirs.Id) return;
                Detach();
                _mine = ExtraDamage.Activate(mine, asAncillary: true);
                _theirs = ExtraDamage.Activate(theirs, asAncillary: true);
            }

            private void Detach()
            {
                _mine?.Remove();
                _theirs?.Remove();
                _mine = null;
                _theirs = null;
            }

            public void Remove()
            {
                Detach();
                _owner.Game.Auras.Remove(this);
                if (_owner.OngoingEffect == this) _owner.OngoingEffect = null;
            }

            public void Clone(IPlayable clone) => Activate(clone);
        }
    }
}
