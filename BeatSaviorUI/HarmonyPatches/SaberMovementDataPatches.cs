using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using BeatSaviorUI.Stats;
using HarmonyLib;

namespace BeatSaviorUI.HarmonyPatches
{
	[HarmonyPatch(typeof(SaberMovementData), "ComputeSwingRating", new Type[] { typeof(bool), typeof(float) })]
	public static class SaberMovementDataPatches
	{
		static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			// Before the final clamp: if (swingRating > 1f) swingRating = 1f;
			// Pass the unclamped before-cut rating to AddPreswing.
			var matcher = new CodeMatcher(instructions)
				.End()
				.MatchStartBackwards(
					new CodeMatch(i => i.IsLdloc()),
					new CodeMatch(i => i.opcode == OpCodes.Ldc_R4 && i.operand is float f && f == 1f),
					new CodeMatch(i => i.opcode == OpCodes.Ble_Un_S || i.opcode == OpCodes.Ble_Un))
				.ThrowIfInvalid("BeatSaviorUI: could not find swing rating clamp in SaberMovementData.ComputeSwingRating");

			var load = new CodeInstruction(matcher.Opcode, matcher.Operand);
			load.MoveLabelsFrom(matcher.Instruction);

			return matcher
				.Insert(load, new CodeInstruction(OpCodes.Call, SwingTranspilerHandler.AddPreswingMethodInfo))
				.InstructionEnumeration();
		}
	}
}