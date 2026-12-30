// 缺卡验收复用单卡断言，专项与全量执行采用同一套行为检查。
internal static class AuditMissingProof
{
    [GroupProof("audit-missing")]
    internal static void Run()
    {
        SW_092Proof.Run();
        JAM_004Proof.Run();
        WON_062Proof.Run();
    }
}
