// 哈卡的鲜血（TRL_541t，引擎文件 Sets/League/TRL_541t.cs）：哈卡亡语洗进双方牌库的「抽到即施放」法术。
// 一张牌一组断言：卡表数值、抽到即施放的三件事（打自己英雄 3 点、洗两张复制回牌库、手牌不因这次抽牌变厚——
// 基线定义里卡文外的 DrawTask「每次抽到即施放多抽一张、连成级联」就是这条的回归闸）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

internal static class TRL_541tProof
{
    private const string Id = "TRL_541t";

    [GroupProof("card-TRL_541t")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DrawCastRunsTheCardText();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1,
            $"Hakkar's Blood is a 1 mana spell: {card.Cost} mana, type {card.Type}");
    }

    private static void DrawCastRunsTheCardText()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.PutOnTop(player, Id);
        int deck = player.DeckZone.Count, hand = player.HandZone.Count, health = player.Hero.Health;
        Generic.Draw(player);
        Check(player.Hero.Health == health - 3, $"the hero takes 3: {player.Hero.Health}/{health}");
        Check(player.DeckZone.Count == deck + 1 && player.DeckZone.Count(c => c.Card.Id == Id) == 2,
            $"one drawn, two copies shuffled back: deck {player.DeckZone.Count} (was {deck})");
        Check(player.HandZone.Count == hand,
            $"no extra draw beyond the cast itself: hand {player.HandZone.Count} (was {hand})");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
