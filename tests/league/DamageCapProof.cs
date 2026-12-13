using System.Linq;

// 「你的英雄每次只会受到 N 点伤害」的规则场景（Actions/DamageCapRules.cs）：卡在自己的文件里声明上限，引擎在英雄
// 受伤害的入口（Character.TakeDamage）问一次。规则的出处和读法都在 DamageCapRules 的注释里；脱罪力证（REV_504）
// 这张卡自己的断言在 Cards/REV_504.cs。这里正反两面：上限在场就压下——场上的随从（活化铠甲 LOE_119）和挂在英雄
// 身上的附魔（脱罪力证 REV_504e）走同一个钩子，失效就不再压（沉默、死亡、被摘）；护甲从压过的数目里扣；每一次伤害
// 结算各自是一个事件；上限先于伤害转移者（博尔夫·碎盾 AT_124 只接压过的那一下，规则书的例子）；寒冰
// 屏障（EX1_295）在压完之后才判致命（规则书 DH7 的例子）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DamageCapProof
{
    private const string Alibi = "REV_504";      // 脱罪力证：附魔持有者，本机制的另一张卡
    private const string Armor = "LOE_119";      // 活化铠甲：4 费 4/4 法师随从，光环式的上限持有者
    private const string Bolf = "AT_124";        // 博尔夫·碎盾：6 费 3/9，「每当你的英雄受到伤害，改为由本随从承担」
    private const string IceBlock = "EX1_295";   // 寒冰屏障：奥秘，致命伤害防止

    [GroupProof("damage-cap")]
    internal static void Run()
    {
        TheBoardMinionCapsItsOwnHeroOnly();
        SilenceAndDeathEndTheAura();
        TheEnchantmentHolderGoesThroughTheSameHook();
        EachHitIsItsOwnEvent();
        ArmorAbsorbsTheCappedHit();
        TheCapGoesFirstAndTheRedirectorTakesTheCappedHit();
        IceBlockSeesTheCappedDamage();
    }

    // 场上的活化铠甲：自己的英雄一发 5 点只掉 1；对面的英雄不受它保护（各管各的）。
    private static void TheBoardMinionCapsItsOwnHeroOnly()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Armor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Armor));
        Check(player.Hero.Health == 30, "the hero starts at 30 Health");
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == 29, $"a 5 damage hit loses 1: {player.Hero.Health}");
        MechanicProof.Damage(game, foe.Hero, 5);
        Check(foe.Hero.Health == 25, $"the other player's hero is not protected by it: {foe.Hero.Health}");
    }

    // 沉默、死亡都让光环式的上限失效。
    private static void SilenceAndDeathEndTheAura()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Armor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Armor));
        var armor = player.BoardZone.Single(m => m.Card.Id == Armor);
        armor.Silence();
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == 25, $"a silenced Animated Armor caps nothing: {player.Hero.Health}");

        var game2 = MechanicProof.NewGame();
        var player2 = game2.Player1;
        MechanicProof.SetHand(player2, Armor);
        MechanicProof.Mana(player2, 10);
        MechanicProof.Play(player2, MechanicProof.InHand(player2, Armor));
        var armor2 = player2.BoardZone.Single(m => m.Card.Id == Armor);
        MechanicProof.Damage(game2, armor2, 4);
        Check(armor2.IsDead, "the 4/4 Animated Armor died to the 4 damage hit");
        MechanicProof.Damage(game2, player2.Hero, 5);
        Check(player2.Hero.Health == 25, $"a dead Animated Armor caps nothing: {player2.Hero.Health}");
    }

    // 场上的随从和挂在英雄身上的附魔走同一个钩子：两个都在压到 1，随从失效了附魔还在压。
    private static void TheEnchantmentHolderGoesThroughTheSameHook()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Armor, Alibi);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Armor));
        MechanicProof.Play(player, MechanicProof.InHand(player, Alibi));
        var armor = player.BoardZone.Single(m => m.Card.Id == Armor);
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == 29, $"both holders cap the hit to 1: {player.Hero.Health}");

        armor.Silence();
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == 28, $"the silenced minion is out but the enchantment still caps: {player.Hero.Health}");

        MechanicProof.Damage(game, armor, 4);
        Check(armor.IsDead, "the silenced Animated Armor died to the 4 damage hit");
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == 27, $"with only the enchantment left the hit still loses 1: {player.Hero.Health}");
    }

    // 每一次伤害结算各自是一个事件：一发 5 点只掉 1，三发各 1 点掉 3。
    private static void EachHitIsItsOwnEvent()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Alibi);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Alibi));
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == 29, $"the 5 damage hit lost 1: {player.Hero.Health}");
        for (int hit = 0; hit < 3; hit++)
        {
            MechanicProof.Damage(game, player.Hero, 1);
            Check(player.Hero.Health == 28 - hit, $"hit {hit + 1} of 1 damage is its own event: {player.Hero.Health}");
        }
    }

    // 护甲从压过的数目里扣（Damage 页：护甲先于生命值扣）：护甲 3 时一发 5 点是甲掉 1、血不掉；
    // 护甲 1 时这一发被甲整段吸掉（甲 0、血不掉）。
    private static void ArmorAbsorbsTheCappedHit()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Alibi);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Alibi));
        MechanicProof.Armor(player, 3);
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Armor == 2 && player.Hero.Health == 30,
            $"the capped hit took 1 from the 3 Armor: {player.Hero.Armor} Armor, {player.Hero.Health} Health");

        var game2 = MechanicProof.NewGame();
        var player2 = game2.Player1;
        MechanicProof.SetHand(player2, Alibi);
        MechanicProof.Mana(player2, 10);
        MechanicProof.Play(player2, MechanicProof.InHand(player2, Alibi));
        MechanicProof.Armor(player2, 1);
        MechanicProof.Damage(game2, player2.Hero, 5);
        Check(player2.Hero.Armor == 0 && player2.Hero.Health == 30,
            $"the capped hit was absorbed by the whole Armor: {player2.Hero.Armor} Armor, {player2.Hero.Health} Health");
    }

    // 上限先压、转移者后接（规则书 DH7 的例子：「If you have Animated Armor and Bolf Ramshield, regardless of order of
    // play, your Bolf Ramshield will intercept 1 damage.」）：活化铠甲和博尔夫·碎盾都在场，5 点的一击博尔夫只承担 1，
    // 英雄不掉血；没有活化铠甲时博尔夫承担整击（扣掉护甲以后的余段）。
    private static void TheCapGoesFirstAndTheRedirectorTakesTheCappedHit()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Armor, Bolf);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Armor));
        MechanicProof.Play(player, MechanicProof.InHand(player, Bolf));
        var bolf = player.BoardZone.Single(m => m.Card.Id == Bolf);
        Check(bolf.Health == 9, "Bolf Ramshield is a 3/9");
        MechanicProof.Damage(game, player.Hero, 5);
        Check(player.Hero.Health == 30, $"the hero lost no Health: {player.Hero.Health}");
        Check(bolf.Health == 8, $"with the cap in play the redirector intercepts 1: {bolf.Health}");

        var game2 = MechanicProof.NewGame();
        var player2 = game2.Player1;
        MechanicProof.SetHand(player2, Bolf);
        MechanicProof.Mana(player2, 10);
        MechanicProof.Play(player2, MechanicProof.InHand(player2, Bolf));
        var bolf2 = player2.BoardZone.Single(m => m.Card.Id == Bolf);
        MechanicProof.Armor(player2, 2);
        MechanicProof.Damage(game2, player2.Hero, 5);
        Check(player2.Hero.Health == 30 && player2.Hero.Armor == 0,
            $"without a cap the Armor absorbs its part and the hero keeps its Health: {player2.Hero.Health}, {player2.Hero.Armor} Armor");
        Check(bolf2.Health == 6, $"without a cap the redirector takes the remaining 3: {bolf2.Health}");
    }

    // 寒冰屏障在压完之后才判致命（规则书 DH7 的例子）：有上限时对手回合的 4 点只掉 1、冰块还在；
    // 没有上限时冰块防住致命一击。奥秘按引擎的读法在主人的回合是疲劳的（Game 的回合开始/结束对秘密区的
    // IsExhausted 置位），所以两局都过一轮再打这致命的一下。
    private static void IceBlockSeesTheCappedDamage()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, IceBlock, Armor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, IceBlock));
        Check(player.SecretZone.Count == 1, "Ice Block is played as a Secret");
        MechanicProof.Damage(game, player.Hero, 26);
        Check(player.Hero.Health == 4, "the hero is at 4 Health");
        MechanicProof.Play(player, MechanicProof.InHand(player, Armor));
        MechanicProof.EndTurn(player);
        Check(player.SecretZone.Count == 1, "Ice Block survives my turn end");
        MechanicProof.Damage(game, player.Hero, 4);
        Check(player.Hero.Health == 3, $"the hit lost 1 before Ice Block checked: {player.Hero.Health}");
        Check(player.SecretZone.Count == 1, $"Ice Block stays: {player.SecretZone.Count} secrets");

        var game2 = MechanicProof.NewGame();
        var player2 = game2.Player1;
        MechanicProof.SetHand(player2, IceBlock);
        MechanicProof.Mana(player2, 10);
        MechanicProof.Play(player2, MechanicProof.InHand(player2, IceBlock));
        MechanicProof.Damage(game2, player2.Hero, 26);
        Check(player2.Hero.Health == 4, "the hero is at 4 Health");
        MechanicProof.EndTurn(player2);
        MechanicProof.Damage(game2, player2.Hero, 4);
        Check(player2.Hero.Health == 4, $"Ice Block prevented the fatal hit: {player2.Hero.Health}");
        Check(player2.SecretZone.Count == 0, $"Ice Block was spent: {player2.SecretZone.Count} secrets");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
