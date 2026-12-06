using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HomeHub.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Devices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DeviceType = table.Column<byte>(type: "tinyint", nullable: false),
                    Hostname = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    IpAddress = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: true),
                    MacAddress = table.Column<string>(type: "varchar(17)", unicode: false, maxLength: 17, nullable: true),
                    Location = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Devices", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MetricDefinitions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Category = table.Column<byte>(type: "tinyint", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ValueType = table.Column<byte>(type: "tinyint", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MetricDefinitions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Agents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    AgentIdentifier = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApiKeyHash = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    Version = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    OperatingSystem = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Architecture = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LastHeartbeatAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RegisteredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Agents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Agents_Devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DeviceChecks",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    IsOnline = table.Column<bool>(type: "bit", nullable: false),
                    ResponseTimeMs = table.Column<int>(type: "int", nullable: true),
                    CheckedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceChecks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeviceChecks_Devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DeviceComponents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    ParentComponentId = table.Column<long>(type: "bigint", nullable: true),
                    ComponentType = table.Column<byte>(type: "tinyint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Identifier = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    Manufacturer = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeviceComponents_DeviceComponents_ParentComponentId",
                        column: x => x.ParentComponentId,
                        principalTable: "DeviceComponents",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DeviceComponents_Devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Printers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Protocol = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FirmwareVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Printers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Printers_Devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Services",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CheckType = table.Column<byte>(type: "tinyint", nullable: false),
                    Target = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CheckIntervalSeconds = table.Column<int>(type: "int", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Services", x => x.Id);
                    table.CheckConstraint("CK_Services_CheckIntervalSeconds", "[CheckIntervalSeconds] > 0");
                    table.ForeignKey(
                        name: "FK_Services_Devices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "Devices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PrintJobs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PrinterId = table.Column<int>(type: "int", nullable: false),
                    ExternalJobId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FinishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrintJobs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PrintJobs_Printers_PrinterId",
                        column: x => x.PrinterId,
                        principalTable: "Printers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ServiceChecks",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ServiceId = table.Column<int>(type: "int", nullable: false),
                    IsAvailable = table.Column<bool>(type: "bit", nullable: false),
                    ResponseTimeMs = table.Column<int>(type: "int", nullable: true),
                    HttpStatusCode = table.Column<short>(type: "smallint", nullable: true),
                    CheckedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceChecks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ServiceChecks_Services_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DeviceMetricSamples",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ComponentId = table.Column<long>(type: "bigint", nullable: false),
                    MetricDefinitionId = table.Column<int>(type: "int", nullable: false),
                    AgentId = table.Column<int>(type: "int", nullable: true),
                    PrintJobId = table.Column<long>(type: "bigint", nullable: true),
                    NumericValue = table.Column<decimal>(type: "decimal(20,4)", precision: 20, scale: 4, nullable: true),
                    BooleanValue = table.Column<bool>(type: "bit", nullable: true),
                    TextValue = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RecordedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceMetricSamples", x => x.Id);
                    table.CheckConstraint("CK_DeviceMetricSamples_SingleValue", "(CASE WHEN [NumericValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [BooleanValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [TextValue] IS NULL THEN 0 ELSE 1 END) = 1");
                    table.ForeignKey(
                        name: "FK_DeviceMetricSamples_Agents_AgentId",
                        column: x => x.AgentId,
                        principalTable: "Agents",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DeviceMetricSamples_DeviceComponents_ComponentId",
                        column: x => x.ComponentId,
                        principalTable: "DeviceComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DeviceMetricSamples_MetricDefinitions_MetricDefinitionId",
                        column: x => x.MetricDefinitionId,
                        principalTable: "MetricDefinitions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_DeviceMetricSamples_PrintJobs_PrintJobId",
                        column: x => x.PrintJobId,
                        principalTable: "PrintJobs",
                        principalColumn: "Id");
                });

            migrationBuilder.InsertData(
                table: "MetricDefinitions",
                columns: new[] { "Id", "Category", "Description", "DisplayName", "Key", "Unit", "ValueType" },
                values: new object[,]
                {
                    { 1, (byte)1, null, "CPU Usage", "cpu.usage", "%", (byte)1 },
                    { 2, (byte)2, null, "CPU Temperature", "cpu.temperature", "°C", (byte)1 },
                    { 3, (byte)3, null, "CPU Clock", "cpu.clock", "MHz", (byte)1 },
                    { 4, (byte)1, null, "GPU Usage", "gpu.usage", "%", (byte)1 },
                    { 5, (byte)2, null, "GPU Temperature", "gpu.temperature", "°C", (byte)1 },
                    { 6, (byte)4, null, "GPU VRAM Usage", "gpu.vram.used", "B", (byte)1 },
                    { 7, (byte)5, null, "GPU Fan Speed", "gpu.fan.speed", "RPM", (byte)1 },
                    { 8, (byte)7, null, "GPU Power Consumption", "gpu.power", "W", (byte)1 },
                    { 9, (byte)6, null, "Disk Read Speed", "disk.read.rate", "B/s", (byte)1 },
                    { 10, (byte)6, null, "Disk Write Speed", "disk.write.rate", "B/s", (byte)1 },
                    { 11, (byte)6, null, "Network Download", "network.receive.rate", "B/s", (byte)1 },
                    { 12, (byte)6, null, "Network Upload", "network.transmit.rate", "B/s", (byte)1 },
                    { 13, (byte)4, null, "Memory Usage", "memory.used", "B", (byte)1 },
                    { 14, (byte)5, null, "Fan Speed", "fan.speed", "RPM", (byte)1 },
                    { 15, (byte)4, null, "Memory Total", "memory.total", "B", (byte)1 },
                    { 16, (byte)4, null, "Disk Used", "disk.used", "B", (byte)1 },
                    { 17, (byte)4, null, "Disk Total", "disk.total", "B", (byte)1 },
                    { 18, (byte)4, null, "GPU VRAM Total", "gpu.vram.total", "B", (byte)1 },
                    { 19, (byte)10, null, "System Uptime", "system.uptime", "s", (byte)1 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Agents_AgentIdentifier",
                table: "Agents",
                column: "AgentIdentifier",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Agents_ApiKeyHash",
                table: "Agents",
                column: "ApiKeyHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Agents_DeviceId",
                table: "Agents",
                column: "DeviceId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeviceChecks_DeviceId_CheckedAtUtc",
                table: "DeviceChecks",
                columns: new[] { "DeviceId", "CheckedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DeviceComponents_DeviceId_Identifier",
                table: "DeviceComponents",
                columns: new[] { "DeviceId", "Identifier" },
                unique: true,
                filter: "[Identifier] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceComponents_DeviceId_ParentComponentId",
                table: "DeviceComponents",
                columns: new[] { "DeviceId", "ParentComponentId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeviceComponents_ParentComponentId",
                table: "DeviceComponents",
                column: "ParentComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceMetricSamples_AgentId_RecordedAtUtc",
                table: "DeviceMetricSamples",
                columns: new[] { "AgentId", "RecordedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DeviceMetricSamples_ComponentId_MetricDefinitionId_RecordedAtUtc",
                table: "DeviceMetricSamples",
                columns: new[] { "ComponentId", "MetricDefinitionId", "RecordedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DeviceMetricSamples_MetricDefinitionId",
                table: "DeviceMetricSamples",
                column: "MetricDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceMetricSamples_PrintJobId",
                table: "DeviceMetricSamples",
                column: "PrintJobId");

            migrationBuilder.CreateIndex(
                name: "IX_Devices_MacAddress",
                table: "Devices",
                column: "MacAddress",
                unique: true,
                filter: "[MacAddress] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MetricDefinitions_Key",
                table: "MetricDefinitions",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Printers_DeviceId",
                table: "Printers",
                column: "DeviceId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobs_PrinterId_CreatedAtUtc",
                table: "PrintJobs",
                columns: new[] { "PrinterId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceChecks_ServiceId_CheckedAtUtc",
                table: "ServiceChecks",
                columns: new[] { "ServiceId", "CheckedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Services_DeviceId",
                table: "Services",
                column: "DeviceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeviceChecks");

            migrationBuilder.DropTable(
                name: "DeviceMetricSamples");

            migrationBuilder.DropTable(
                name: "ServiceChecks");

            migrationBuilder.DropTable(
                name: "Agents");

            migrationBuilder.DropTable(
                name: "DeviceComponents");

            migrationBuilder.DropTable(
                name: "MetricDefinitions");

            migrationBuilder.DropTable(
                name: "PrintJobs");

            migrationBuilder.DropTable(
                name: "Services");

            migrationBuilder.DropTable(
                name: "Printers");

            migrationBuilder.DropTable(
                name: "Devices");
        }
    }
}
