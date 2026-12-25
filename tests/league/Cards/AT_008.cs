using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 考达拉幼龙（AT_008，dbf 2544，行为留在 TgtCardsGen 的 INSPIRE 复位）：6 费 6/7 法师史诗随从（facts 现值）。
// 卡表文本「你的英雄技能可以使用任意次数。」——上游实现（每次用完技能把 EXHAUSTED 清零）一直带着
// TODO&&Test 注释没有断言；这组断言把它钉住：有龙时用完一次技能立刻重新可用，没龙时一次就休眠。
// 英雄技能不走 MechanicProof.Find：Options 给的 HERO_POWER 任务不带 Source（装备位技能在
// Controller 的门里按 heroPowerId=0 发，Source 是 null）、也不带 Target，按来源找永远找不到。
// 可不可用用 Options 里有没有 HERO_POWER 任务判；结算用直接构造的 HeroPowerTask.Any(player, 目标)
// ——pre-phase 照常闸休眠与费用（HeroPower.IsPlayableByPlayer 含 !IsExhausted、CanPay）。
internal static class AT_008Proof
{
    private const string Id = "AT_008";
    private const string Power = "CS2_034";   // 火焰冲击（CS2_034）：法师英雄技能，对任意角色造成 1 点伤害

    [GroupProof("card-AT_008")]
    internal static void Run()
    {
        var card = Cards.FromId(Id);
        Check(card != null, "the base card is in the registry");
        Check(card.Type == CardType.MINION && card.Cost == 6
            && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 7,
            $"Coldarra Drake is a 6 mana 6/7 minion (facts 现值): {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        UnlimitedUsesWithDrake();
        ExhaustedWithoutDrake();
    }

    // 装备位技能的可用性：Options 里有没有 HERO_POWER 任务（休眠或付不起时这个门不发任务）。
    private static bool PowerOffered(Controller player) =>
        player.Options().OfType<HeroPowerTask>().Any();

    private static void UnlimitedUsesWithDrake()
    {
        var game = MechanicProof.NewGame();
        var p1 = game.Player1;
        MechanicProof.SetHand(p1, Id);
        MechanicProof.Mana(p1, 10);
        MechanicProof.Play(p1, MechanicProof.InHand(p1, Id));
        MechanicProof.HeroPower(p1, Power);
        Check(PowerOffered(p1), "the hero power is offered with the drake in play");
        Check(game.Process(HeroPowerTask.Any(p1, game.Player2.Hero)), "the first use is accepted");
        Check(PowerOffered(p1), "Coldarra Drake offers the hero power again after one use");
        Check(game.Process(HeroPowerTask.Any(p1, game.Player2.Hero)), "the second use is accepted");
        Check(game.Player2.Hero.Damage == 2, "both uses resolved on the enemy hero");
    }

    private static void ExhaustedWithoutDrake()
    {
        var game = MechanicProof.NewGame();
        var p1 = game.Player1;
        MechanicProof.HeroPower(p1, Power);
        MechanicProof.Mana(p1, 10);
        Check(PowerOffered(p1), "the hero power is offered on its own");
        Check(game.Process(HeroPowerTask.Any(p1, game.Player2.Hero)), "the first use is accepted");
        Check(p1.Hero.HeroPower.IsExhausted, "the hero power is exhausted after one use");
        Check(!game.Process(HeroPowerTask.Any(p1, game.Player2.Hero)),
            "without the drake the second use in the same turn is rejected");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
