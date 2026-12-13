using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks.PlayerTasks;

// 铁匠锤（DED_527，引擎文件 Sets/League/DED_527.cs）：4 费 5/1 的战士稀有武器，可交易，
// 卡表文本「可交易 在你交易此牌后，获得+2耐久度。」
// 一张牌一组断言：卡表数值；交易后 +2 耐久跟着实体走（牌库里 3、抽回来打出去 5/3、没交易过的还是 5/1、
// 交易抽到的另一份不加）；末尾冒烟（铁匠锤加 14 张经典牌，15 个 id）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BlacksmithingHammerProof
{
    private const string Id = "DED_527", Enchant = "DED_527e";
    private const string Raptor = MechanicProof.Raptor;   // 2 费 3/2，交易抽到的替代牌

    [GroupProof("card-DED_527")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        TradeForgesTheHammer();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.WEAPON && card.Cost == 4 && card[GameTag.ATK] == 5 && card[GameTag.DURABILITY] == 1
            && card.Class == CardClass.WARRIOR && card.Rarity == Rarity.RARE && card[GameTag.TRADEABLE] == 1,
            $"Blacksmithing Hammer is a 4 mana 5/1 Warrior rare tradeable weapon: {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.DURABILITY]}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Text.Contains("Durability"),
            $"its enchantment is the +2 Durability one: {enchant.Text}");
    }

    // 两把铁匠锤在手里，牌库顶摆一个随从当替代牌：交易第一把——1 费、替代牌抽到手、被交易的
    // 那把回牌库并且耐久是 3；第二把没交易过，打出去是 5/1；被交易的那把抽回来打出去是 5/3。
    private static void TradeForgesTheHammer()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Id);
        LeagueCardsProof.PutOnTop(player, Raptor);
        var traded = player.HandZone.First(c => c.Card.Id == Id);
        MechanicProof.Mana(player, 10);
        var trade = player.Options().OfType<TradeCardTask>().FirstOrDefault(t => t.Source.Id == traded.Id);
        Check(trade != null, "trading the hammer is a legal action");
        Check(game.Process(trade), "trading the hammer is accepted");
        Check(player.UsedMana == 1, $"the trade costs 1 mana: {player.UsedMana} used");
        Check(player.HandZone.Count == 2 && player.HandZone.Last().Card.Id == Raptor,
            $"the replacement was drawn from the top of the deck: [{string.Join(", ", player.HandZone.Select(c => c.Card.Id))}]");
        Check(traded.Zone.Type == Zone.DECK && traded[GameTag.DURABILITY] == 3,
            $"the traded hammer is back in the deck with 3 Durability: {traded[GameTag.DURABILITY]}");

        var untraded = player.HandZone.First(c => c.Card.Id == Id);
        Check(untraded.Id != traded.Id && untraded[GameTag.DURABILITY] == 1,
            $"the hand copy was not traded and is still 5/1: {untraded[GameTag.DURABILITY]}");
        MechanicProof.Play(player, untraded);
        Check(player.Hero.Weapon == untraded && player.Hero.Weapon.AttackDamage == 5 && player.Hero.Weapon.Durability == 1,
            $"played without trading, the hammer is an equipped 5/1: {player.Hero.Weapon?.AttackDamage}/{player.Hero.Weapon?.Durability}");

        // 再抽回来：交易把它放进了随机位置，用引擎自己的牌库顶移动（不洗牌）把它摆到顶上，抽一次就是它。
        // 一路抽会把手牌抽满，锤就烧掉了。
        player.DeckZone.PutOnTop(traded);
        Generic.Draw(player);
        Check(traded.Zone == player.HandZone, "the traded hammer was drawn back into the hand");
        MechanicProof.Play(player, traded);
        Check(player.Hero.Weapon == traded && player.Hero.Weapon.AttackDamage == 5 && player.Hero.Weapon.Durability == 3,
            $"played after its trade, the hammer is an equipped 5/3: {player.Hero.Weapon?.AttackDamage}/{player.Hero.Weapon?.Durability}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("blacksmithing", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Blacksmithing Hammer was played in the smoke games");
        Console.WriteLine("  Blacksmithing Hammer was played " + run.Played.GetValueOrDefault(Id)
            + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
