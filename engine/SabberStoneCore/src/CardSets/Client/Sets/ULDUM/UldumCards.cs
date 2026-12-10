using System;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.ULDUM
{
    // 奥丹姆奇兵（ULDUM）基础卡里没有行为的卡，一卡一文件，从这里登记（M3 第一批，2026-12-10）。
    internal static class UldumCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            register(DinotamerBrann.DbfId, "ULD_156", DinotamerBrann.Configure);
            register(AncientMysteries.DbfId, "ULD_726", AncientMysteries.Configure);
            register(PlagueOfFlames.DbfId, "ULD_717", PlagueOfFlames.Configure);
            register(ShadowOfDeath.DbfId, "ULD_286", ShadowOfDeath.Configure);
            register(ShadowOfDeath.TokenDbfId, "ULD_286t", ShadowOfDeath.ConfigureToken);
        }
    }
}
