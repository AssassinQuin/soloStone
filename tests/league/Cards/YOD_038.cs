using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 天空上将库拉格（YOD_038，引擎文件 Sets/League/YOD_038.cs）：4 费 2/3 的中立传说海盗随从，
// 「嘲讽，战吼：如果你在本局对战中使用过任务，则召唤一只4/2并具有突袭的鹦鹉。」
// 一组断言：卡表数值、没打过任务不召唤、打过任务后召唤 4/2 突袭的鲨鱼饵、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class YOD_038Proof
{
    private const string Id = "YOD_038", Token = "YOD_038t", Quest = "SW_091";

    [GroupProof("card-YOD_038")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        NoQuestNoParrot();
        PlayedQuestSummonsParrot();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 4 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card.IsRace(Race.PIRATE)
            && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1,
            $"Sky Gen'ral Kragg is a 4 mana 2/3 neutral legendary Pirate with Taunt and a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token[GameTag.ATK] == 4 && token[GameTag.HEALTH] == 2
            && token[GameTag.RUSH] == 1,
            $"Sharkbait is a 4/2 with Rush: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}");
    }

    private static void NoQuestNoParrot()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id,
            $"without a Quest only Kragg is on the board: {string.Join(", ", player.BoardZone.Select(m => m.Card.Id))}");
    }

    private static void PlayedQuestSummonsParrot()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Quest);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Quest));
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 2 && player.BoardZone.Any(m => m.Card.Id == Id) && player.BoardZone.Any(m => m.Card.Id == Token),
            $"after playing a Quest the Battlecry summons Sharkbait: {string.Join(", ", player.BoardZone.Select(m => m.Card.Id))}");
        var parrot = player.BoardZone.Single(m => m.Card.Id == Token);
        Check(parrot.AttackDamage == 4 && parrot.Health == 2 && parrot[GameTag.RUSH] == 1,
            $"Sharkbait is a 4/2 with Rush: {parrot.AttackDamage}/{parrot.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("sky-genral-kragg", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Sky Gen'ral Kragg was played in the smoke games");
        System.Console.WriteLine("  Sky Gen'ral Kragg was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
