using System;
using System.Linq;

// 荣耀包（Fabled）目录迁 facts/league/catalogs/fabled-bundles.json 后的行为闸：包与伴生的判断、组牌校验照旧。
internal static class FabledRulesProof
{
    [GroupProof("fabled-rules")]
    internal static void Run()
    {
        if (!SabberStoneCore.Actions.FabledRules.IsFabled("TIME_009") || SabberStoneCore.Actions.FabledRules.IsFabled("CS2_029"))
            throw new InvalidOperationException("fabled: IsFabled misjudges membership.");
        if (SabberStoneCore.Actions.FabledRules.Bundle("TIME_009").Count != 2
            || SabberStoneCore.Actions.FabledRules.Bundle("TIME_005").Count != 9
            || SabberStoneCore.Actions.FabledRules.Bundle("CS2_029").Count != 0)
            throw new InvalidOperationException("fabled: Bundle returns wrong companion lists.");
        if (!SabberStoneCore.Actions.FabledRules.IsCompanion("TIME_005t1")
            || SabberStoneCore.Actions.FabledRules.IsCompanion("TIME_005")
            || SabberStoneCore.Actions.FabledRules.IsCompanion("CS2_029"))
            throw new InvalidOperationException("fabled: IsCompanion misjudges.");

        // 两张拉法姆：必须报「恰好一张」。
        var errors = SabberStoneCore.Actions.FabledRules.DeckErrors(Enumerable.Repeat("TIME_005", 2).ToArray()).ToArray();
        if (!errors.Any(e => e.Contains("exactly one Timethief Rafaam")))
            throw new InvalidOperationException("fabled: DeckErrors misses the Rafaam count rule.");

        // 有包无伴生：必须报每个伴生都要一份。
        errors = SabberStoneCore.Actions.FabledRules.DeckErrors(new[] { "TIME_009", "TIME_009t2" }).ToArray();
        if (!errors.Any(e => e.Contains("TIME_009 requires exactly one TIME_009t1 per copy.")))
            throw new InvalidOperationException("fabled: DeckErrors misses the companion-per-copy rule.");
    }
}
