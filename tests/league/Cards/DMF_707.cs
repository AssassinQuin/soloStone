using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 鱼人魔术师（DMF_707，引擎文件 Sets/League/DMF_707.cs）：3 费 3/4 的萨满史诗鱼人随从，
// 「在一个友方鱼人死亡后，随机将一张传说随从牌置入你的手牌。」一组断言：卡表数值、友方鱼人死时加一张传说随从进手、
// 非鱼人死亡不触发、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DMF_707Proof
{
    private const string Id = "DMF_707";
    private const string Murloc = "CS2_168"; // Murloc Raider, 1 mana 2/1

    [GroupProof("card-DMF_707")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        FriendlyMurlocDeathAddsALegendaryMinion();
        OtherDeathsDoNotTrigger();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.SHAMAN && card.Rarity == Rarity.EPIC && card.IsRace(Race.MURLOC),
            $"Murloc Magician is a 3 mana 3/4 Shaman epic Murloc: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void FriendlyMurlocDeathAddsALegendaryMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var murloc = LeagueCardsProof.Summon(player, Murloc);
        int before = player.HandZone.Count;
        MechanicProof.Damage(game, murloc, 2);
        Check(player.HandZone.Count == before + 1, $"a friendly Murloc death adds one card to the hand: {before} -> {player.HandZone.Count}");
        var added = player.HandZone[player.HandZone.Count - 1];
        Check(added.Card.Type == CardType.MINION && added.Card.Rarity == Rarity.LEGENDARY,
            $"the added card is a Legendary minion: {added.Card.Id} {added.Card.Type} {added.Card.Rarity}");
    }

    private static void OtherDeathsDoNotTrigger()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var boar = LeagueCardsProof.Summon(player, MechanicProof.Boar);
        int before = player.HandZone.Count;
        MechanicProof.Damage(game, boar, 1);
        Check(player.HandZone.Count == before, "the death of a non-Murloc adds nothing");

        var enemy = game.Player2;
        var enemyMurloc = LeagueCardsProof.Summon(enemy, Murloc);
        MechanicProof.Damage(game, enemyMurloc, 2);
        Check(player.HandZone.Count == before, "an enemy Murloc's death adds nothing");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("murloc-magician", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Murloc Magician was played in the smoke games");
        System.Console.WriteLine("  Murloc Magician was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
