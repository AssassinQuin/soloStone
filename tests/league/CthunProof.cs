using System;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

// 克苏恩（Old God）机制证明：BE_013 克苏恩，帝国之眼的技能分支（外部触发走 CthunRules.Ability，场上激活走
// CthunRules.OnBoardRecipe），数值与落位都钉在这里。
// 数值口径（按记录与 wiki 钉）：克苏恩的愤怒 6 点、厌憎 +2/+2、四技能全触发后的「变为四倍」按 ×4，
// 狂热者（BE_013t5）2/2（基文件刷新后的行，Sets/League/BE_013t5.cs）。
// 依据：
// - 卡面：BE_013t1「造成6点伤害，随机分配到所有敌人身上」、BE_013t2e1 厌憎「+2/+2」、BE_013t5 卡表行 2/2。
// - wiki 的 C'Thun, Eye of the Empire 页 article_notes（private/wiki-cache/cthun-eye.txt）：
//   「Glare of C'Thun will deal 20 damage to an enemy minion. Wrath of C'Thun will deal 24 damage randomly
//   split among enemies. Domain of C'Thun will give two other random friendly minions +8/+8. Servants of
//   C'Thun will summon two 8/8 Fanatics with Taunt.」
// - 记录：10_50_36-01 第 26 步（0 基 25）愤怒 6 发 3+3 落在两只 4 血狂热者、英雄 0；第 22 步（0 基 21）领域
//   2/2→4/4；22_11_40-02 第 37 步与 15_50_05-19 第 38 步愤怒 6 点全在英雄身上；18_20_40_04-02 第 31 步
//   （0 基 29）t4 之后狂热者 2/2。
// 落位：t4 的两只狂热者夹住本体（16_19_43_12-27 第 22 步的形状）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CthunProof
{
    [GroupProof("cthun")]
    internal static void Run()
    {
        FanaticsFlankTheBody();
        WrathDealsSix();
        DomainGivesTwoPlusTwo();
        QuadrupledAbilities();
        Console.WriteLine("PASS cthun: the base Fanatics (2/2) flank the body, the external Wrath deals 6 to the lone"
            + " enemy hero, the external Domain gives exactly +2/+2, and with all four abilities triggered the"
            + " on-board activation runs them quadrupled (Glare 20 with its lifesteal, Wrath 24 split, Domain +8/+8,"
            + " two 8/8 Fanatics flanking the body)");
    }

    private static void FanaticsFlankTheBody()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Wisp);                 // 槽 1
        var cthun = LeagueCardsProof.Summon(player, "BE_013");               // 槽 2
        Check(cthun != null && cthun.ZonePosition == 1, "C'Thun sits on board at the second slot");

        CthunRules.ExternalAbility("client/BE_013/proof").Process(game, player, cthun, null);
        var pending = game.GetPendingDecisions().SingleOrDefault(d => d.Kind != DecisionKind.Options);
        Check(pending != null, "the ability opens its choice among the four C'Thun abilities");
        int pick = pending.Options.Select(o => o.EntityId)
            .First(id => game.IdEntityDic[id].Card.Id == "BE_013t4");
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { pick }), out string error),
            "answering the choice with the t4 Fanatics succeeds: " + error);

        var board = player.BoardZone;
        Check(board.Count == 4, $"two Fanatics joined the two board members: {board.Count}");
        var ids = board.Slots.Select(m => m.Card.Id).ToArray();
        Check(ids.SequenceEqual(new[] { MechanicProof.Wisp, "BE_013t5", "BE_013", "BE_013t5" }),
            "the Fanatics flank the body (first took the body's slot, the body shifted right): " + string.Join(", ", ids));
        Check(game.IdEntityDic[cthun.Id].ZonePosition == 2, "the body moved one slot to the right");
        Check(board.Slots.OfType<Minion>().Where(m => m.Card.Id == "BE_013t5").All(m => m.AttackDamage == 2 && m.Health == 2),
            "the base Fanatics are 2/2 (the card-table value; the base file refresh wrote it into the row;"
            + " records 10_50_36-01 step 22 and 18_20_40_04-02 step 31): "
            + string.Join(", ", board.Slots.OfType<Minion>().Where(m => m.Card.Id == "BE_013t5").Select(m => m.AttackDamage + "/" + m.Health)));
    }

    // 克苏恩的愤怒（BE_013t1）的基础数值 6 点：敌方场上没随从，6 发全落在英雄身上。
    private static void WrathDealsSix()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        var cthun = LeagueCardsProof.Summon(player, "BE_013");

        CthunRules.ExternalAbility("client/BE_013/wrath").Process(game, player, cthun, null);
        AnswerCthunChoice(game, player, "BE_013t1", "the Wrath use");
        Check(enemy.Hero.Health == 24, $"the Wrath dealt exactly 6 to the lone enemy hero (records 22_11_40-02 step 37,"
            + $" 15_50_05-19 step 38): {enemy.Hero.Health}");
    }

    // 克苏恩的领域（BE_013t2）的基础加成 +2/+2：唯一的候选是那只小精灵（1/1 → 3/3）。
    private static void DomainGivesTwoPlusTwo()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var cthun = LeagueCardsProof.Summon(player, "BE_013");
        var friend = LeagueCardsProof.Summon(player, MechanicProof.Wisp);

        CthunRules.ExternalAbility("client/BE_013/domain").Process(game, player, cthun, null);
        AnswerCthunChoice(game, player, "BE_013t2", "the Domain use");
        Check(friend.AttackDamage == 3 && friend.Health == 3,
            $"the Domain's enchant is exactly +2/+2 (record 10_50_36-01 step 22: Fanatics 2/2 to 4/4): "
            + $"{friend.AttackDamage}/{friend.Health}");
    }

    // ×4 倍率（四技能全触发后的「变为四倍」，wiki article_notes 的四个数值）：账本（Ledger）是同管线共享的——
    // 先用别只古神形态的四次外部技能把四个位凑满（t1、t2、t4、t3 各一次；glare 的选目标用场上那只对方诱饵答），
    // 再走 ActivateOldGodTask 激活克苏恩之眼（OnBoardRecipe 那条路才算 Number3），四倍的四项逐个断言：
    // 凝视 20（吸血照伤害量回 20）、愤怒 24 点随机分摊、领域 +8/+8、仆从两只 8/8 夹住本体。
    // 外部路径的倍率恒为 1（「本随从的技能效果变为四倍」只说本体自己的技能），所以先头的四次外部使用都是基础数值。
    private static void QuadrupledAbilities()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        LeagueCardsProof.Summon(enemy, MechanicProof.Wisp);   // glare 的选目标用
        var cthun = LeagueCardsProof.Summon(player, "BE_013");
        string[] order = { "BE_013t1", "BE_013t2", "BE_013t4", "BE_013t3" };
        for (int i = 0; i < 4; i++)
        {
            CthunRules.ExternalAbility("client/BE_013/quad" + i).Process(game, player, cthun, null);
            AnswerCthunChoice(game, player, order[i], $"progress use {i + 1}");
            // glare（t3）答完分支还挂着选目标：把目标用那只诱饵答掉。
            AnswerFirstPending(game, player, $"glare target {i + 1}");
        }
        Check(CthunRules.Progress(player) == 15, "the four external uses filled the shared ledger: " + CthunRules.Progress(player));

        // 外部的愤怒可能把原来那只诱饵打掉也可能没打中：先把它补死，敌方场上清空，后面的分摊断言才钉得住。
        var firstBait = enemy.BoardZone.FirstOrDefault(m => m.Card.Id == MechanicProof.Wisp);
        if (firstBait != null) MechanicProof.Damage(game, firstBait, 1);
        Check(enemy.BoardZone.Count == 0, "the enemy board is empty before the on-board assertions");

        // 凝视 ×4（场上分支是 BE_013t3，OldGodRules.Catalog 的场上目录行）：20 点打在敌随从身上，
        // 吸血照伤害量回 20——先把英雄打到 5，回满到 25。
        LeagueCardsProof.Summon(enemy, MechanicProof.Wisp);
        int heroBefore = player.Hero.Health;
        MechanicProof.Damage(game, player.Hero, heroBefore - 5);
        Check(player.Hero.Health == 5, $"the hero was set to 5 for the lifesteal assertion: {player.Hero.Health}");

        Check(game.Process(new SabberStoneCore.Tasks.PlayerTasks.ActivateOldGodTask(player, cthun)),
            "the Old-God activation processes");
        // 场上目录的凝视分支是 t3（真局分支记录；t6 是同卡旧 dbf，只留在 Resolve 的兼容口）。
        var onBoardOffers = game.GetPendingDecisions().SingleOrDefault(d => d.Kind != DecisionKind.Options)?.Options
            .Select(o => game.IdEntityDic[o.EntityId].Card.Id).ToArray();
        Check(onBoardOffers != null && onBoardOffers.Contains("BE_013t3") && !onBoardOffers.Contains("BE_013t6"),
            "the on-board activation offers the Glare branch as BE_013t3: "
            + string.Join(", ", onBoardOffers ?? Array.Empty<string>()));
        AnswerCthunChoice(game, player, "BE_013t3", "the quadrupled Glare");
        AnswerFirstPending(game, player, "the quadrupled Glare target");
        Check(player.Hero.Health == 25, $"the quadrupled Glare dealt 20 (wiki article_notes) and its lifesteal healed 20: {player.Hero.Health}");
        PassTurn(game);

        // 愤怒 ×4：24 点随机分摊——敌方场上空了，24 点全在敌方英雄身上。一回合一个技能（零售同泰坦），每个技能前过一整回合。
        Check(game.Process(new SabberStoneCore.Tasks.PlayerTasks.ActivateOldGodTask(player, cthun)),
            "the second Old-God activation processes");
        int enemyBefore = enemy.Hero.Health;
        AnswerCthunChoice(game, player, "BE_013t1", "the quadrupled Wrath");
        Check(enemyBefore - enemy.Hero.Health == 24,
            "the quadrupled Wrath dealt exactly 24 (wiki article_notes) to the lone enemy hero: "
            + $"{enemyBefore} -> {enemy.Hero.Health}");
        PassTurn(game);

        // 领域 ×4：+8/+8。此刻「其他友方随从」正是外部 t4 留下的两只 2/2（2/2 → 10/10），断言加成量。
        var friends = player.BoardZone.Where(m => m.Card.Id == "BE_013t5").ToList();
        Check(friends.Count == 2, $"the two base Fanatics from the external use are the only candidates: {friends.Count}");
        Check(game.Process(new SabberStoneCore.Tasks.PlayerTasks.ActivateOldGodTask(player, cthun)),
            "the third Old-God activation processes");
        AnswerCthunChoice(game, player, "BE_013t2", "the quadrupled Domain");
        Check(friends.All(f => f.AttackDamage == 10 && f.Health == 10),
            "the quadrupled Domain gave exactly +8/+8 (wiki article_notes; 2/2 to 10/10): "
            + string.Join(", ", friends.Select(f => f.AttackDamage + "/" + f.Health)));
        PassTurn(game);

        // 仆从 ×4：两只 8/8 夹住本体（旧的 6/9 是按 ×3 折的，没有卡面或记录依据）。
        Check(game.Process(new SabberStoneCore.Tasks.PlayerTasks.ActivateOldGodTask(player, cthun)),
            "the fourth Old-God activation processes");
        AnswerCthunChoice(game, player, "BE_013t4", "the quadrupled Servants");
        var board = player.BoardZone;
        var big = board.Slots.Where(m => m.Card.Id == "BE_013t5").Cast<Minion>().Where(f => f.AttackDamage == 8).ToList();
        Check(big.Count == 2, $"two 8/8 Fanatics summoned by the quadrupled activation: {big.Count}");
        Check(big.All(f => f.AttackDamage == 8 && f.BaseHealth == 8),
            "the activation's Fanatics are 8/8 (wiki article_notes): "
            + string.Join(", ", big.Select(f => f.AttackDamage + "/" + f.BaseHealth)));
        int bodyPos = game.IdEntityDic[cthun.Id].ZonePosition;
        var ids = board.Slots.Select(m => m.Card.Id).ToArray();
        Check(ids[bodyPos] == "BE_013" && ids[bodyPos - 1] == "BE_013t5" && ids[bodyPos + 1] == "BE_013t5",
            "the 8/8 Fanatics flank the body: " + string.Join(", ", ids));
    }

    private static void AnswerCthunChoice(Game game, Controller player, string cardId, string what)
    {
        var pending = game.GetPendingDecisions().SingleOrDefault(d => d.Kind != DecisionKind.Options);
        Check(pending != null, $"{what}: a choice is pending");
        int pick = pending.Options.Select(o => o.EntityId).First(id => game.IdEntityDic[id].Card.Id == cardId);
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { pick }), out string error),
            $"{what}: answered with {cardId}: " + error);
    }

    private static void AnswerFirstPending(Game game, Controller player, string what)
    {
        var pending = game.GetPendingDecisions().SingleOrDefault(d => d.Kind != DecisionKind.Options);
        if (pending == null) return;
        int pick = pending.Options.Select(o => o.EntityId).First();
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { pick }), out string error),
            $"{what}: answered with the first offer: " + error);
    }

    // 过一整回合（自己结束、对手也结束），回到当前玩家的行动阶段——古神一回合一个技能。
    private static void PassTurn(Game game)
    {
        MechanicProof.EndTurn(game.Player1);
        MechanicProof.EndTurn(game.Player2);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("cthun: " + message);
    }
}
