using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 并鳍奇兵（TSC_960，引擎文件 Sets/League/TSC_960.cs）：3 费 2/1 鱼人，「突袭。战吼：召唤一个本随从的复制。」
// 断言：卡表数值；打出后召唤复制、落在本体右边、两只都带突袭；复制按当时实体状态来
// （手里的 +1/+1 附魔 REV_332e 挂上去再打出，2/1 变 3/2，复制也是 3/2）；场满（第七个位置）复制召唤不出来；冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TSC_960Proof
{
    private const string Id = "TSC_960";
    private const string Enchant = "REV_332e";   // 心能提取者的 +1/+1 附魔，proof 里当现成的 +1/+1 用

    [GroupProof("card-TSC_960")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        PlaySummonsCopyToTheRight();
        CopyCarriesCurrentState();
        FullBoardLeavesNoCopy();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 3 && card[GameTag.ATK] == 2
            && card[GameTag.HEALTH] == 1 && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE
            && card[GameTag.CARDRACE] == 14 && card[GameTag.RUSH] == 1 && card[GameTag.BATTLECRY] == 1,
            $"Twin-fin Fin Twin is a 3 mana 2/1 neutral Murloc with Rush and a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, race {card[GameTag.CARDRACE]}");
    }

    private static void PlaySummonsCopyToTheRight()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Minion[] twins = player.BoardZone.ToArray();
        Check(twins.Length == 2 && twins.All(m => m.Card.Id == Id),
            $"playing it summons a copy: board [{string.Join(", ", twins.Select(m => m.Card.Id + "@" + m.ZonePosition))}]");
        Check(twins[1].ZonePosition == twins[0].ZonePosition + 1 && twins[1].Id != twins[0].Id,
            "the copy is a different entity to the right of the original");
        Check(twins.All(m => m.AttackDamage == 2 && m.BaseHealth == 1 && m[GameTag.RUSH] == 1),
            $"both twins are 2/1 with Rush: {string.Join(", ", twins.Select(m => m.AttackDamage + "/" + m.BaseHealth))}");
    }

    private static void CopyCarriesCurrentState()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        var inHand = MechanicProof.InHand(player, Id);
        Generic.AddEnchantmentBlock(game, Cards.FromId(Enchant), inHand, inHand);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, inHand);
        Minion[] twins = player.BoardZone.ToArray();
        Check(twins.Length == 2 && twins.All(m => m.AttackDamage == 3 && m.BaseHealth == 2),
            $"the copy is a copy of the minion as it is now, buff included (2/1 +1/+1): {string.Join(", ", twins.Select(m => m.AttackDamage + "/" + m.BaseHealth))}");
    }

    private static void FullBoardLeavesNoCopy()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => m.Card.Id == Id) == 1,
            $"on a full board after the play the copy fizzles: {player.BoardZone.Count} minions, one Twin-fin");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke(Id, new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Twin-fin Fin Twin was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
