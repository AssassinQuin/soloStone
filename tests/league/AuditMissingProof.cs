// 缺卡验收复用单卡断言，专项与全量执行采用同一套行为检查。
internal static class AuditMissingProof
{
    [GroupProof("audit-missing")]
    internal static void Run()
    {
        SW_092Proof.Run();
        JAM_004Proof.Run();
        WON_062Proof.Run();
        TTN_716Proof.Run();
        TOY_512Proof.Run();
        WON_041Proof.Run();
        WON_041tProof.Run();
        WON_041t2Proof.Run();
        WON_041t3Proof.Run();
        WON_041t4Proof.Run();
    }
}
