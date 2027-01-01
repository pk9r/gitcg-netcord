using GitcgEngine.Model;

namespace GitcgEngine.Engine;

public static class DicePaymentValidator
{
    public static bool TryValidatePayment(
        PlayerState player,
        RngMode rngMode,
        IReadOnlyList<int> spentDieIds,
        DiceCost cost,
        out List<DieInstance> selectedDice,
        out string? errorCode,
        out string? errorMessage
    )
    {
        selectedDice = [];

        if (spentDieIds.Distinct().Count() != spentDieIds.Count)
        {
            errorCode = "DUPLICATE_DIE_ID";
            errorMessage = "SpentDieIds must not contain duplicate die IDs.";
            return false;
        }

        if (spentDieIds.Count != cost.TotalDice)
        {
            errorCode = "INVALID_DICE_COUNT";
            errorMessage = $"Expected {cost.TotalDice} dice, received {spentDieIds.Count}.";
            return false;
        }

        foreach (var dieId in spentDieIds)
        {
            var die = player.Dice.FirstOrDefault(d => d.DieId == dieId);
            if (die is null)
            {
                errorCode = "DIE_NOT_FOUND";
                errorMessage = $"Die {dieId} was not found in {player.Id}'s dice pool.";
                return false;
            }

            if (die.Type == DiceType.Unknown && rngMode != RngMode.External)
            {
                errorCode = "UNKNOWN_DIE_NOT_ALLOWED";
                errorMessage = "Unknown dice cannot be spent in Simulated mode.";
                return false;
            }

            selectedDice.Add(die);
        }

        var remaining = selectedDice.ToList();

        // 1. Fixed/matching element cost
        if (cost.MatchingElement > 0)
        {
            var requiredType = ToDiceType(cost.FixedElement);
            for (var i = 0; i < cost.MatchingElement; i++)
            {
                var idx = remaining.FindIndex(d => d.Type == requiredType);
                if (idx < 0)
                {
                    idx = remaining.FindIndex(d => d.Type == DiceType.Omni);
                }

                if (idx < 0 && rngMode == RngMode.External)
                {
                    idx = remaining.FindIndex(d => d.Type == DiceType.Unknown);
                }

                if (idx < 0)
                {
                    errorCode = "INSUFFICIENT_MATCHING_DICE";
                    errorMessage = $"Missing required {cost.FixedElement} or Omni die.";
                    return false;
                }

                remaining.RemoveAt(idx);
            }
        }

        // 2. Same-element cost (any single concrete element + Omni / Unknown in External mode)
        if (cost.SameElement > 0)
        {
            var concreteGroups = remaining
                .Where(d => d.Type is not (DiceType.Omni or DiceType.Unknown))
                .GroupBy(d => d.Type)
                .OrderByDescending(g => g.Count())
                .ToArray();

            var flexCount = remaining.Count(d => d.Type == DiceType.Omni || (rngMode == RngMode.External && d.Type == DiceType.Unknown));
            var bestConcreteCount = concreteGroups.Length > 0 ? concreteGroups[0].Count() : 0;

            if (bestConcreteCount + flexCount < cost.SameElement)
            {
                errorCode = "INSUFFICIENT_SAME_ELEMENT_DICE";
                errorMessage = $"Cannot satisfy same-element cost of {cost.SameElement}.";
                return false;
            }

            var targetElement = concreteGroups.Length > 0 ? concreteGroups[0].Key : DiceType.Omni;
            for (var i = 0; i < cost.SameElement; i++)
            {
                var idx = remaining.FindIndex(d => d.Type == targetElement);
                if (idx < 0)
                {
                    idx = remaining.FindIndex(d => d.Type == DiceType.Omni);
                }

                if (idx < 0 && rngMode == RngMode.External)
                {
                    idx = remaining.FindIndex(d => d.Type == DiceType.Unknown);
                }

                remaining.RemoveAt(idx);
            }
        }

        // 3. Unaligned cost already satisfied by exact TotalDice count check.
        errorCode = null;
        errorMessage = null;
        return true;
    }

    public static DiceType ToDiceType(ElementType element) => element switch
    {
        ElementType.Cryo => DiceType.Cryo,
        ElementType.Hydro => DiceType.Hydro,
        ElementType.Pyro => DiceType.Pyro,
        ElementType.Electro => DiceType.Electro,
        ElementType.Anemo => DiceType.Anemo,
        ElementType.Geo => DiceType.Geo,
        ElementType.Dendro => DiceType.Dendro,
        _ => DiceType.Omni
    };
}
