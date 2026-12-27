using AutonomiaSaaS.Modules.AgentRuntime.CostLogger.Storage;
using OrchardCore.Data.Migration;

namespace AutonomiaSaaS.Modules.AgentRuntime.CostLogger.Migrations;

public sealed class CostLoggerMigrations : DataMigration
{
    public async Task<int> CreateAsync()
    {
        await SchemaBuilder.CreateMapIndexTableAsync(typeof(CostLogEntryIndex), table => table
            .Column<long>("TaskId")
            .Column<string>("AgentName", column => column.WithLength(200))
            .Column<DateTime>("CreatedUtc"), null);

        await SchemaBuilder.AlterIndexTableAsync(typeof(CostLogEntryIndex), table => table
            .CreateIndex("IDX_CostLogEntryIndex_TaskId", "TaskId"), null);

        await SchemaBuilder.AlterIndexTableAsync(typeof(CostLogEntryIndex), table => table
            .CreateIndex("IDX_CostLogEntryIndex_AgentName_CreatedUtc", "AgentName", "CreatedUtc"), null);

        return 1;
    }
}
