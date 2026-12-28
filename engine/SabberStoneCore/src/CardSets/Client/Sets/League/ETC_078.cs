// MC布林顿（ETC_078）单卡行为文件：战吼给双方各装备一把麦克风，对手的破损麦克风使装备它的英雄受到的伤害加 1。
// 挂钩点：LeagueCardAttribute 自动登记；两把麦克风的行为在它们自己的单卡文件 ETC_078t.cs 与 ETC_078t2.cs（数字行在 facts）。
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// MC布林顿（ETC_078，dbf 90603）：5 费 5/5 机械传说随从。
    /// 卡面文本「战吼：双方玩家各装备一把1/2的麦克风。你对手的麦克风使其受到的所有伤害增加1点！」。
    /// 规则出处（Hearthstone Wiki 的 MC Blingtron 页）：页面没有备注一节，按卡面文本实现；卡面的关联牌列的是
    /// 黄金麦克风（ETC_078t2，dbf 96957，卡面无文本）和破损的麦克风（ETC_078t，dbf 94858，
    /// 卡面「Your hero takes 1 additional damage from all sources.」）。
    /// 读法：加伤害的是「你对手的麦克风」，所以诅咒只挂在破损的麦克风上，自己拿的是无文本的黄金麦克风。
    /// 诅咒实现：PREDAMAGE 触发器写在武器卡自己的 Power.Trigger 上（伤害加 1 照虚触侍从 SW_446 的写法，
    /// 0 点伤害不加）——WeaponTask 装备时激活、Hero.ClearWeapon 摘除，麦克风在装备着才加伤害，
    /// 换掉/砍坏即失效（触发器声明在 ETC_078t.cs；零售日志里的 ETC_078e2 附魔形态不走：它如果常驻在
    /// 英雄上，武器离手也生效，与武器文本相悖）。
    /// 已有武器时装备是替换（引擎 Hero.AddWeapon 的既有口径：旧武器进墓地并触发亡语）。
    /// </summary>
    internal static class MCBlingtron
    {
        private const string BrokenMicId = "ETC_078t";
        private const string GoldenMicId = "ETC_078t2";

        [LeagueCard("ETC_078", 90603, Version = "af361a019664")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(EquipMicrophones) };
            // 两把麦克风的行为在它们自己的单卡文件（ETC_078t.cs 的 PREDAMAGE 触发器、ETC_078t2.cs 白板）：
            // 按标准形态登记到卡表实例上——运行时 new Card 会造出第二个同 id 实例，快照序列化的 FromId
            // 短路对不上它，ContinuationRegistry 构造遍历（只走 Cards.All）也键不到它 Power 图里的委托。
        }

        private static void EquipMicrophones(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Equip(controller, GoldenMic);
            Equip(controller.Opponent, BrokenMic);
        }

        // 光环/触发器先激活再进英雄（走 WeaponTask 装备路径的同一段）。
        private static void Equip(Controller controller, Card micCard)
        {
            if (!(Entity.FromCard(controller, micCard) is Weapon weapon)) return;
            weapon.Card.Power?.Aura?.Activate(weapon);
            weapon.Card.Power?.Trigger?.Activate(weapon);
            controller.Hero.AddWeapon(weapon);
        }

        // 破损的麦克风（ETC_078t，dbf 94858）：1 费 1/2 武器，装备着的英雄受到的所有伤害加 1；行为读点在 ETC_078t.cs。
        private static Card BrokenMic => Cards.FromId(BrokenMicId);

        // 黄金麦克风（ETC_078t2，dbf 96957）：1 费 1/2 武器，卡面无文本；行为读点在 ETC_078t2.cs。
        private static Card GoldenMic => Cards.FromId(GoldenMicId);
    }
}
