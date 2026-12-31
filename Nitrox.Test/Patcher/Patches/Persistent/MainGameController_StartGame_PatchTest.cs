using System.Reflection.Emit;
using HarmonyLib;

namespace NitroxPatcher.Patches.Persistent;

[TestClass]
public class MainGameController_StartGame_PatchTest
{
    [TestMethod]
    public void AStartGameWithFewerWaitScreenRemovesFailsThePatchInsteadOfLeavingTheJoinStuck()
    {
        CodeInstruction remove = new(MainGameController_StartGame_Patch.INJECTION_OPCODE, MainGameController_StartGame_Patch.INJECTION_OPERAND);
        List<CodeInstruction> twoRemoves = [remove, new CodeInstruction(OpCodes.Nop), remove, new CodeInstruction(OpCodes.Ret)];

        Invoking(() => MainGameController_StartGame_Patch.Transpiler(MainGameController_StartGame_Patch.TARGET_METHOD, twoRemoves).ToList())
            .Should().Throw<InvalidOperationException>().WithMessage("*2 calls*");
    }
}
