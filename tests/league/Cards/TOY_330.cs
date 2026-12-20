using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// 奇利亚斯豪华版3000型（TOY_330，引擎文件 Sets/League/TOY_330.cs）：可收集的卡 0 费 0/0，开局按两个模块合成；
// 八个模块和能量模块的附魔各有一条断言。合成本身的规则（28 种组合、每个模块的效果打出来是什么样）在 SideboardProof。
internal static class TOY_330Proof
{
    private const string Id = "TOY_330";

    [GroupProof("card-TOY_330")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, SideboardProof.Recursive, SideboardProof.Haywire, SideboardProof.Power, SideboardProof.Pylon,
            SideboardProof.Virus, SideboardProof.Twin, SideboardProof.Ticking, SideboardProof.Perfect, "TOY_330t94e");
        var card = Cards.FromId(Id);
        Check(card.Cost == 0 && card[GameTag.ATK] == 0 && card[GameTag.HEALTH] == 0 && card.Collectible && card[GameTag.RARITY] == (int)Rarity.LEGENDARY
            && card.IsRace(Race.MECHANICAL) && DeckbuildingRules.ZilliaxModules.Length == 8,
            "the collectible card is a 0 mana 0/0 legendary Mech that takes two of eight modules");
        Check(!LeaguePools.Extras(OfflinePoolPolicy.Load().BuildManifest()).Any(c => c.Id == Id) && DeckbuildingRules.NeverGenerated(Id),
            "the game never generates it");

        Module(SideboardProof.Recursive, 1, 1, 1, c => c.Deathrattle && c.Power.DeathrattleTask != null, "Deathrattle: Shuffle this into your deck");
        Module(SideboardProof.Haywire, 2, 4, 4, c => c.Power.Trigger.Type == TriggerType.TURN_END, "at the end of your turn, 3 damage to your hero");
        Module(SideboardProof.Power, 2, 1, 3, c => c.Power.Trigger.Type == TriggerType.TURN_START, "at the start of your turn, double this minion's Attack");
        Module(SideboardProof.Pylon, 3, 2, 2, c => ((Aura)c.Power.Aura).Type == AuraType.BOARD_EXCEPT_SOURCE, "an aura over the other friendly minions");
        Module(SideboardProof.Virus, 4, 2, 5, c => c.CantBeTargetedBySpells && c.Poisonous, "Elusive and Poisonous");
        Module(SideboardProof.Twin, 4, 3, 3, c => c.Power.PowerTask is SummonCopyTask, "Battlecry: Summon a copy of this");
        Module(SideboardProof.Ticking, 4, 1, 3, c => c.Power.Aura is AdaptiveCostEffect, "a cost that follows the friendly minions");
        Module(SideboardProof.Perfect, 5, 3, 2, c => c.Taunt && c.DivineShield && c.LifeSteal && c.Rush, "Divine Shield, Taunt, Lifesteal, Rush");

        var doubled = Cards.FromId("TOY_330t94e");
        Check(doubled.Type == CardType.ENCHANTMENT && doubled.Power?.Enchant != null, "TOY_330t94e is the enchantment that doubles a minion's Attack");

        var game = SideboardProof.ZilliaxGame(SideboardProof.Twin, SideboardProof.Perfect);
        var player = game.Player1;
        var zilliax = player.HandZone.Single(c => c.Card.Id == Id);
        Check(zilliax.Cost == 9 && zilliax[GameTag.ATK] == 6 && zilliax[GameTag.HEALTH] == 5, "Twin and Perfect make a 9 mana 6/5");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, zilliax);
        Check(player.BoardZone.Count == 2 && player.BoardZone.All(m => m.Card.Id == Id && m.AttackDamage == 6 && m.Health == 5 && m.HasTaunt),
            "played: the 6/5 with Taunt, and its copy beside it");
    }

    private static void Module(string id, int cost, int attack, int health, System.Func<Card, bool> behaviour, string what)
    {
        var card = Cards.FromId(id);
        Check(card.Cost == cost && card[GameTag.ATK] == attack && card[GameTag.HEALTH] == health && !card.Collectible
            && card.Type == CardType.MINION, $"{id} is a {cost} mana {attack}/{health} module");
        Check(behaviour(card), $"{id}: {what}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
