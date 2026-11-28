using Microsoft.EntityFrameworkCore.Design;

namespace CHIFA.Agent.Data;

/// <summary>Used only by <c>dotnet ef</c> to create migrations.</summary>
public class AgentDbContextFactory : IDesignTimeDbContextFactory<AgentDbContext>
{
    public AgentDbContext CreateDbContext(string[] args) => new(AgentDbContext.Options("Data Source=design.db"));
}
