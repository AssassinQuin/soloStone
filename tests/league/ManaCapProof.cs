using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 法力上限「设为 N」（Actions/Generic.SetMaxMana）：上限是控制者身上的 MAXRESOURCES，每回合开始长水晶到它为止，各处获得水晶也以它为顶。
// 样本是野性之心古夫（AV_205，Sets/League/AV_205.cs）。规则出处写在 SetMaxMana 和卡文件头的注释里。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ManaCapProof
{
    private const string Guff = "AV_205", Nurture = "AV_205p", Reno = "WW_0700";

    [GroupProof("mana-cap")]
    internal static void Run()
    {
        MechanicProof.Registered(Guff, Nurture);
        ItIsSetToTwenty();
        TheCrystalsGrowToTheNewMaximum();
        ItIsSetNotRaised();
        ItStaysWhenTheHeroIsReplaced();
        ACopyKeepsIt();
    }

    // 打出古夫：上限从 10 变成 20，得一个空的水晶，抽一张牌；英雄、护甲、英雄技能换好；对手的上限不动。
    private static void ItIsSetToTwenty()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Guff, MechanicProof.Raptor);
        MechanicProof.Mana(player, 10);
        int deck = player.DeckZone.Count, hand = player.HandZone.Count;
        Check(player[GameTag.MAXRESOURCES] == 10 && player.BaseMana == 10, "the maximum starts at 10");
        MechanicProof.Play(player, MechanicProof.InHand(player, Guff));
        Check(player[GameTag.MAXRESOURCES] == 20, $"the maximum is set to 20: {player[GameTag.MAXRESOURCES]}");
        Check(player.BaseMana == 11 && player.RemainingMana == 5,
            $"an empty Mana Crystal: 11 permanent, and the 5 left after the card's cost are still the only mana ({player.BaseMana}, {player.RemainingMana})");
        Check(player.DeckZone.Count == deck - 1 && player.HandZone.Count == hand,
            $"drew a card: deck {deck} to {player.DeckZone.Count}, hand {hand} to {player.HandZone.Count} after the card left and one came");
        Check(player.Hero.Card.Id == Guff && player.Hero.Health == 30 && player.Hero.Armor == 5 && player.Hero.HeroPower.Card.Id == Nurture,
            $"the hero is Guff at 30 Health and 5 Armor with Nurture: {player.Hero.Card.Id}, {player.Hero.Health}, {player.Hero.Armor}, {player.Hero.HeroPower.Card.Id}");
        Check(foe[GameTag.MAXRESOURCES] == 10 && foe.BaseMana == 0, "the opponent's maximum is untouched");
    }

    // 之后每回合开始照常长一颗，到 20 为止（Mana 页：换了上限之后规则照旧）。
    private static void TheCrystalsGrowToTheNewMaximum()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Guff);
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Guff));
        Check(player.BaseMana == 6, $"5 crystals and the empty one: {player.BaseMana}");
        for (int turn = 0; turn < 14; turn++)
        {
            MechanicProof.EndTurn(player);
            MechanicProof.EndTurn(foe);
        }
        Check(player.BaseMana == 20 && player.RemainingMana == 20, $"fourteen turn starts later: 20 of 20 ({player.BaseMana}, {player.RemainingMana})");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(player.BaseMana == 20, $"and it stops there: {player.BaseMana}");
    }

    // 是「设为 20」，不是「至少 20」（古夫页 30.2.0 的修正记录）：原来高于 20 的上限被拉回 20。
    private static void ItIsSetNotRaised()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Guff);
        MechanicProof.Mana(player, 10);
        player[GameTag.MAXRESOURCES] = 25;
        player.BaseMana = 24;
        game.DeathProcessingAndAuraUpdate();
        Check(player[GameTag.MAXRESOURCES] == 25 && player.BaseMana == 24, "a maximum above 20 to begin with");
        MechanicProof.Play(player, MechanicProof.InHand(player, Guff));
        Check(player[GameTag.MAXRESOURCES] == 20, $"it is set to 20: {player[GameTag.MAXRESOURCES]}");
        Check(player.BaseMana == 20 && player.RemainingMana == 15,
            $"the crystals above the new maximum are lost, and the empty one has no room at the cap: {player.BaseMana} permanent, {player.RemainingMana} left");
    }

    // 页面备注：换了别的英雄牌，上限还是 20（它是玩家的，不是英雄的）。
    private static void ItStaysWhenTheHeroIsReplaced()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Guff, Reno);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Guff));
        Check(player[GameTag.MAXRESOURCES] == 20, "Guff set it to 20");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Reno));
        Check(player.Hero.Card.Id == Reno && player.Hero.HeroPower.Card.Id != Nurture,
            $"another hero card was played: {player.Hero.Card.Id} with {player.Hero.HeroPower.Card.Id}");
        Check(player[GameTag.MAXRESOURCES] == 20, $"and the maximum is still 20: {player[GameTag.MAXRESOURCES]}");
    }

    // 模拟器每一步都复制一局：上限跟着玩家走。
    private static void ACopyKeepsIt()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Guff);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Guff));
        var copy = game.CloneExact();
        Check(copy.Player1[GameTag.MAXRESOURCES] == 20 && copy.Player1.BaseMana == 11 && copy.Player2[GameTag.MAXRESOURCES] == 10,
            "a copy of the game keeps the maximum on the player");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
