using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BeatSaviorUI.Stats;
using HarmonyLib;

namespace BeatSaviorUI.HarmonyPatches
{
	[HarmonyPatch(typeof(SaberSwingRatingCounter), "ProcessNewData")]
	public static class SaberSwingRatingCounterPatches
	{
		private static readonly FieldInfo rateBeforeCut = AccessTools.Field(typeof(SaberSwingRatingCounter), "_rateBeforeCut");
		private static readonly FieldInfo afterCutRating = AccessTools.Field(typeof(SaberSwingRatingCounter), "_afterCutRating");

		public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var matcher = new CodeMatcher(instructions);

			// Before: if (_rateBeforeCut) _beforeCutRating = _saberMovementData.ComputeSwingRating(...);
			matcher.MatchStartForward(
					new CodeMatch(OpCodes.Ldarg_0),
					new CodeMatch(OpCodes.Ldfld, rateBeforeCut))
				.ThrowIfInvalid("BeatSaviorUI: could not find _rateBeforeCut check in SaberSwingRatingCounter.ProcessNewData");

			var first = new CodeInstruction(OpCodes.Ldarg_0);
			first.MoveLabelsFrom(matcher.Instruction);
			matcher.Insert(first, new CodeInstruction(OpCodes.Call, SwingTranspilerHandler.PreparePreswingMethodInfo));

			// Before each clamp: if (_afterCutRating > 1f) _afterCutRating = 1f;
			// Pass the unclamped after-cut rating to AddPostswing.
			var clampPattern = new[]
			{
				new CodeMatch(OpCodes.Ldarg_0),
				new CodeMatch(OpCodes.Ldfld, afterCutRating),
				new CodeMatch(i => i.opcode == OpCodes.Ldc_R4 && i.operand is float f && f == 1f),
				new CodeMatch(i => i.opcode == OpCodes.Ble_Un_S || i.opcode == OpCodes.Ble_Un)
			};

			matcher.Start().MatchStartForward(clampPattern)
				.ThrowIfInvalid("BeatSaviorUI: could not find _afterCutRating clamp in SaberSwingRatingCounter.ProcessNewData");

			while (matcher.IsValid)
			{
				var load = new CodeInstruction(OpCodes.Ldarg_0);
				load.MoveLabelsFrom(matcher.Instruction);
				matcher.InsertAndAdvance(
						load,
						new CodeInstruction(OpCodes.Ldarg_0),
						new CodeInstruction(OpCodes.Ldfld, afterCutRating),
						new CodeInstruction(OpCodes.Call, SwingTranspilerHandler.AddPostswingMethodInfo))
					.Advance(1)
					.MatchStartForward(clampPattern);
			}

			return matcher.InstructionEnumeration();
		}
	}
}
