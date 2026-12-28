// TTN_842（永恒者尤顿）逐卡证明：行为、快照往返回归闸（五发实爆回归）与冒烟局。
// 挂钩点：GroupProof("card-TTN_842")；引擎侧行为文件 Sets/League/TTN_842.cs。
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 永恒者尤顿（TTN_842，引擎文件 Sets/League/TTN_842.cs）的逐卡证明：卡表数值、卡面文本、
// 抽到第一张法术即对敌人施放复制（法术本身的费用不花）、每回合只对第一张生效（同回合第二张不施放、
// 随从不算）、下个回合重置（再抽再施放）、附魔激活的局快照往返不炸（五发 seed 927000 实爆的回归闸）、
// 末尾一行冒烟局。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class JotuntheEternalProof
{
    private const string Id = "TTN_842";
    private const string Enchant = "TTN_842t1";
    private const string Fireball = "CS2_029";     // 4 费法术：造成 6 点伤害
    private const string ArcaneIntellect = "CS2_023"; // 3 费法术：抽两张牌

    [GroupProof("card-TTN_842")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        FirstSpellDrawnIsCastAtEnemies();
        OnlyTheFirstSpellEachTurn();
        TheNextTurnResetsTheMarker();
        SnapshotKeepsWorking();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 5 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.LEGENDARY,
            $"Jotun, the Eternal is a 5 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} {card.Class} legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: For the rest of the game, cast a copy of the first spell you draw each turn at enemies."), $"its text: {text}");
        Check(Cards.FromId(Enchant) != null,
            "the playerbound enchantment TTN_842t1 has a league row (facts definition; its behaviour is declared on the card-table instance)");
    }

    // 抽到的第一张法术被复制施放：火球打在对手英雄脸上（场上没有敌人随从，合法敌人只有英雄），
    // 我不花火球的法力，手里的火球还在（施放的是复制）。
    private static void FirstSpellDrawnIsCastAtEnemies()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, Fireball);
        PutOnTop(player, Fireball);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        int handBefore = player.HandZone.Count;
        int manaBefore = player.RemainingMana;
        Generic.Draw(player);
        Check(foe.Hero.Damage == 6,
            $"the drawn fireball is cast at the enemy hero: {foe.Hero.Damage} damage");
        Check(player.RemainingMana == manaBefore, "the copy is cast for free");
        Check(MechanicProof.Hand(player).Length == handBefore + 1 && MechanicProof.Hand(player).Last() == Fireball,
            "the drawn fireball itself is still in my hand");
    }

    // 每回合第一张：同回合连抽两张法术只施放一次；抽到的是随从就不施放。
    private static void OnlyTheFirstSpellEachTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, Fireball, ArcaneIntellect, MechanicProof.Wisp);
        PutOnTop(player, MechanicProof.Wisp); PutOnTop(player, ArcaneIntellect); PutOnTop(player, Fireball);   // 依次落末端，末尾最顶 = 火球先抽（施放）、然后秘法（不再施放）、最后小精灵
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));

        Generic.Draw(player);                       // 第一张：火球 → 施放
        Check(foe.Hero.Damage == 6, "the first drawn spell is cast at the enemy");
        int damage = foe.Hero.Damage;
        Generic.Draw(player);                       // 第二张：秘法智慧 → 不再施放
        Check(foe.Hero.Damage == damage, "a second spell drawn the same turn is not cast");
        Generic.Draw(player);                       // 第三张：小精灵 → 随从，不施放
        Check(foe.Hero.Damage == damage, "a drawn minion is not cast");
    }

    // 下个回合重置：再抽到法术再施放一次。
    private static void TheNextTurnResetsTheMarker()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, Fireball);
        PutOnTop(player, Fireball);
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Generic.Draw(player);
        Check(foe.Hero.Damage == 6, "the effect resets each turn: the next turn's first spell is cast again");
    }

    // 快照回归闸：附魔激活的局必须能存快照并回读——TTN_842t1 曾是运行时构造卡，注册表键不到它
    // Power 图里的委托，SaveSnapshot 抛 "Unsupported snapshot continuation"（五发 seed 927000 实爆）。
    private static void SnapshotKeepsWorking()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, Fireball);
        PutOnTop(player, Fireball);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Generic.Draw(player);                       // 附魔触发：施放复制
        byte[] bytes = game.SaveSnapshot();
        Game loaded = Game.LoadSnapshot(bytes);
        Check(loaded != null && loaded.Player1.HandZone.Count == player.HandZone.Count,
            "a game with the playerbound enchantment survives a snapshot round-trip");
    }

    // 冒烟：他在贪心对局里打完一整局。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("jotun", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Jotun, the Eternal was played in the smoke games");
        Console.WriteLine($"  Jotun, the Eternal was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    // 置顶（MechanicProof 没有置顶 API）：SetHand 先把牌放手里，再塞回牌库顶——DeckZone 的顶是
    // 末端（TopCard = _entities[_count-1]），Add 不带 position 落在末尾就是顶；Shuffle=false 测试局顶序完全可控。
    private static void PutOnTop(Controller player, string id)
    {
        var playable = MechanicProof.InHand(player, id);
        player.DeckZone.Add(player.HandZone.Remove(playable));
    }
}
