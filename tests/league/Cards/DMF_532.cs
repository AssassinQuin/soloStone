// 马戏团融合怪（DMF_532，引擎文件 Sets/League/DMF_532.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class CircusAmalgamProof
{
    private const string Id = "DMF_532";

    private static readonly Race[] EveryMinionType = {
        Race.BEAST, Race.DRAGON, Race.DEMON, Race.MURLOC, Race.MECHANICAL,
        Race.PIRATE, Race.TOTEM, Race.ELEMENTAL, Race.UNDEAD
    };

    [GroupProof("card-DMF_532")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        HasAllMinionTypesOnTheBoard();
        BeastFlagsInBeastLines();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON,
            $"Circus Amalgam is a 4 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} neutral common: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Taunt <i>This has all minion types.</i>"), $"its text: {text}");
    }

    // 「全部随从类型」落在卡面：行里是 CARDRACE=ALL 加嘲讽，九个常规类型个个都算。
    private static void HasAllMinionTypesOnTheBoard()
    {
        var card = Cards.FromId(Id);
        Check(card[GameTag.CARDRACE] == (int)Race.ALL && card[GameTag.TAUNT] == 1,
            $"the row carries race ALL and Taunt: race {card[GameTag.CARDRACE]}, taunt {card[GameTag.TAUNT]}");
        Check(EveryMinionType.All(t => card.IsRace(t)),
            "the card answers IsRace for every regular minion type");
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var amalgam = LeagueCardsProof.Summon(player, Id);
        Check(amalgam.HasTaunt && EveryMinionType.All(t => amalgam.Card.IsRace(t)),
            $"the board minion has Taunt and every type: {Board(player)}");
    }

    // 野兽词条的读点吃到融合怪：按野兽数加段的那类判定把它当野兽（DED_007 的 IsRace 口径）。
    private static void BeastFlagsInBeastLines()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var amalgam = LeagueCardsProof.Summon(player, Id);
        Check(amalgam.Card.IsRace(Race.BEAST), "Circus Amalgam counts as a Beast for beast-counting lines");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("circus-amalgam", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "the greedy mirror played Circus Amalgam");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
