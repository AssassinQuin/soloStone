using System;
using System.Linq;
using System.Runtime.Serialization;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Snapshots;

// 旧引擎的独立定义编码含类型编号，不能用当前编码器重生成期望值。
internal static class AuditSnapshotProof
{
    [GroupProof("audit-snapshot")]
    internal static void Run()
    {
        var game = MechanicProof.NewGame();
        const string oldDefinition = "A3oAAAABnwEAAAIAAAAAAAAAAAGfAQAAvwAAAAAAAAABRgAAAAAAAAAAAAAAAZMBAAAAAZMBAAAAAZMBAAAAAZMBAAAAAZMBAAAAAAE9AAAADAAAAAAAAAABkwEAAAABkwEAAAABnwEAAAEAAAAAAAAAAZMBAAAAAAGTAQAAAAGTAQAAAAGTAQAAAAT/////pAEAAAAAAAABkwEAAAABkwEAAAAAAAGTAQAAAAGTAQAAAAGTAQAAAAGfAQAAAQAAAAAAAAABnwEAAAAAAAAAAAAAAZMBAAAAAAABpAEAAAdDUzJfMTY4AZMBAAABAZMBAAAAAZMBAAAAAZMBAAAAAZMBAAAAAZMBAAAAAZMBAAAAAZMBAAAAAZMBAAAAAaQBAAANTXVybG9jIFJhaWRlcgABkwEAAAABnwEAAAAAAAAAAAAAAASVAQAATgAAAJ8BAAAAAAAAAZMBAAAAAAGTAQAAAAGTAQAAAASbAQAAVAAAAAEAAAABVAAAAA4AAAAAAAAAAZMBAAAABJUBAABGAAAAnwEAAAAAAAABkwEAAAABkwEAAAAAAZMBAAAAAZMBAAAAAAGfAQAAAAAAAAAAAAAAAZMBAAAABJUBAABGAAAAnwEAAAsAAAADlwEAAEYAAACfAQAAAUYAAAAtAAAAAAAAAAGfAQAAAQAAAAAAAAADlwEAAEYAAACfAQAAAUYAAAAvAAAAAAAAAAGfAQAAAgAAAAAAAAADlwEAAEYAAACfAQAAAUYAAAAwAAAAAAAAAAGfAQAAAQAAAAAAAAADlwEAAEYAAACfAQAAAUYAAAC3AAAAAAAAAAGfAQAAAgAAAAAAAAADlwEAAEYAAACfAQAAAUYAAADHAAAAAAAAAAGfAQAADAAAAAAAAAADlwEAAEYAAACfAQAAAUYAAADIAAAAAAAAAAGfAQAADgAAAAAAAAADlwEAAEYAAACfAQAAAUYAAADJAAAAAAAAAAGfAQAAAgAAAAAAAAADlwEAAEYAAACfAQAAAUYAAADKAAAAAAAAAAGfAQAABAAAAAAAAAADlwEAAEYAAACfAQAAAUYAAADLAAAAAAAAAAGfAQAAAgAAAAAAAAADlwEAAEYAAACfAQAAAUYAAAD7AAAAAAAAAAGfAQAAAQAAAAAAAAADlwEAAEYAAACfAQAAAUYAAABBAQAAAAAAAAGfAQAAAQAAAAAAAAAAAAFaAAAAAAAAAAAAAAABkwEAAAAAAAABkwEAAAABPwAAAAQAAAAAAAAAAZMBAAAAAZMBAAAAAVQAAAAOAAAAAAAAAAA=";
        var decoded = SnapshotCodec.DecodeDefinition(oldDefinition);
        MechanicProof.Check(decoded.Id == "CS2_168" && SnapshotCodec.EncodeDefinition(Cards.FromId(decoded.Id), detached: true) == oldDefinition,
            "historical definition bytes must be readable and unchanged");
        MechanicProof.Check(SnapshotSchema.Id(typeof(Card)) == 122 && SnapshotSchema.Id(typeof(Game)) == 172
            && SnapshotSchema.Id(typeof(string)) == 420, "published IDs");
        var names = SnapshotTypeNames.Published;
        var types = Enumerable.Range(0, names.Length).Select(SnapshotSchema.Type).ToArray();
        var reversed = types.Reverse().Prepend(typeof(AuditSnapshotProof));
        MechanicProof.Check(SnapshotSchema.Bind(names, reversed).SequenceEqual(types),
            "extra and reordered runtime types cannot renumber old entries");
        Reject(() => SnapshotSchema.Bind(names, types.Skip(1)));
        Reject(() => SnapshotSchema.Bind(names.Append(names[0]), types));
        Reject(() => SnapshotSchema.Type(-1));
        Reject(() => SnapshotSchema.Type(types.Length));
        bool unsupported = false;
        try { SnapshotSchema.Id(typeof(AuditSnapshotProof)); }
        catch (NotSupportedException) { unsupported = true; }
        MechanicProof.Check(unsupported, "unpublished types cannot be encoded");
        byte[] snapshot = game.SaveSnapshot();
        MechanicProof.Check(Game.LoadSnapshot(snapshot).SaveSnapshot().SequenceEqual(snapshot), "snapshot round trip");
        Console.WriteLine($"snapshot schema {SnapshotSchema.Fingerprint}, {types.Length} types");
    }

    private static void Reject(Action operation)
    {
        try { operation(); }
        catch (SerializationException) { return; }
        throw new InvalidOperationException("invalid snapshot table or key was accepted");
    }
}
