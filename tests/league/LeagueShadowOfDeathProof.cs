using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
// 死亡之影（ULD_286 + 衍生 ULD_286t）的行为（M3 第一批任务 8）：
// 选一个随从，往自己牌库洗 3 张「暗影」；暗影抽到时施放，召唤该随从的一份副本。
// 暗影实体用 TAG_SCRIPT_DATA_NUM_1 带着目标实体号；目标死了就从死亡事实的冻结定义里召唤。
// 已查明的边界（2026-12-10，待负责人裁决，见 tracker 第 9 节）：引擎的抽牌烧牌路径（手牌满）
// 不结算 TopdeckTask（Draw.cs:107 只在卡进了手牌时结算），所以被烧掉的暗影不会施放。
internal static class LeagueShadowOfDeathProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("shadow-of-death")]
    internal static void Run()
    {
        Stats();
        ShufflesThreeTaggedShadows();
        DrawnShadowSummonsTheCopy();
        DeadTargetStillSummons();
        Console.WriteLine("PASS shadow of death: three Shadows enter the deck tagged with the chosen minion, drawing"
            + " one summons a copy of it, and a dead target still yields its copy from the frozen definition");
    }

    // 卡面数值与卡表一致：ULD_286 是 4 费法术，ULD_286t 是 4 费「抽到时施放」法术。
    private static void Stats()
    {
        var card = Cards.FromId("ULD_286");
        Check(card.Cost == 4 && card.Type == CardType.SPELL, "Shadow of Death is a 4-cost spell");
        Check(card.Implemented, "Shadow of Death is implemented");
        var token = Cards.FromId("ULD_286t");
        Check(token.Cost == 4 && token.Type == CardType.SPELL, "the Shadow is a 4-cost spell");
        Check(token[GameTag.CASTSWHENDRAWN] != 0, "the Shadow casts when drawn");
        Check(token.Implemented, "the Shadow is implemented");
    }

    // 对场上随从施放：牌库 +3 张暗影，每张都带着目标的实体号，目标本身不动。
    private static void ShufflesThreeTaggedShadows()
    {
        var game = LeagueCardsProof.NewGame(false, "ULD_286");
        var player = game.Player1;
        var boar = LeagueCardsProof.Summon(player, "SW_075");
        int deckBefore = player.DeckZone.Count;
        LeagueCardsProof.Play(game, "ULD_286", boar.Id);
        Check(player.DeckZone.Count == deckBefore + 3, "three Shadows entered the deck");
        var shadows = player.DeckZone.Where(c => c.Card.Id == "ULD_286t").ToList();
        Check(shadows.Count == 3, "all three added cards are Shadows");
        Check(shadows.All(s => s[GameTag.TAG_SCRIPT_DATA_NUM_1] == boar.Id), "every Shadow carries the target's entity id");
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Id == boar.Id, "the chosen minion itself is untouched");
    }

    // 抽到一张暗影：召唤目标的一份副本（同卡、同攻血），暗影离场消耗。
    private static void DrawnShadowSummonsTheCopy()
    {
        var game = LeagueCardsProof.NewGame(false, "ULD_286");
        var player = game.Player1;
        var boar = LeagueCardsProof.Summon(player, "SW_075");
        LeagueCardsProof.Play(game, "ULD_286", boar.Id);
        var shadow = player.DeckZone.First(c => c.Card.Id == "ULD_286t");
        int deckBefore = player.DeckZone.Count;
        Generic.Draw(player, shadow);
        Check(player.DeckZone.Count == deckBefore - 1, "the drawn Shadow left the deck");
        Check(!player.HandZone.Any(c => c.Card.Id == "ULD_286t"), "the drawn Shadow did not stay in hand");
        Check(player.BoardZone.Count == 2, "the copy joined the target on board");
        var copy = player.BoardZone.FirstOrDefault(m => m.Id != boar.Id);
        Check(copy != null && copy.Card.Id == boar.Card.Id, "the summoned minion is a copy of the target");
        Check(copy != null && copy.AttackDamage == boar.AttackDamage && copy.Health == boar.Health,
            "the copy has the target's attack and health");
    }

    // 目标在抽到之前死掉：照样从死亡事实的冻结定义里召唤副本。
    private static void DeadTargetStillSummons()
    {
        var game = LeagueCardsProof.NewGame(false, "ULD_286");
        var player = game.Player1;
        var boar = LeagueCardsProof.Summon(player, "SW_075");
        LeagueCardsProof.Play(game, "ULD_286", boar.Id);
        boar.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.Count == 0, "the target died before the draw");
        var shadow = player.DeckZone.First(c => c.Card.Id == "ULD_286t");
        Generic.Draw(player, shadow);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == "SW_075",
            "a dead target still yields its copy from the frozen definition");
    }
}
