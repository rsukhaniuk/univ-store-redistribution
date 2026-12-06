using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Planning;

/// <summary>Baseline 1: no transfers.</summary>
public sealed class NoTransferPlanner : IPlanner
{
    public string Name => "1. Без перевезень";
    public IReadOnlyList<Transfer> Plan(PlanningInput input) => [];
}
