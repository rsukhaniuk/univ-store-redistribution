using StoreRedistribution.Core.Models;

namespace StoreRedistribution.Core.Planning;

public interface IPlanner
{
    string Name { get; }
    IReadOnlyList<Transfer> Plan(PlanningInput input);
}
