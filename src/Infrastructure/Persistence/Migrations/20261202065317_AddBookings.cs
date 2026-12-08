// <copyright file="20261202065317_AddBookings.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LocalService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBookings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Bookings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false, defaultValue: "Pending"),
                    ProviderResponseAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CancellationActor = table.Column<string>(type: "text", nullable: true),
                    CancellationReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bookings", x => x.Id);
                    table.CheckConstraint("CK_Bookings_Cancelled_Requires_Actor_And_CancelledAt", "\"Status\" <> 'Cancelled' OR (\"CancellationActor\" IS NOT NULL AND \"CancelledAt\" IS NOT NULL)");
                    table.CheckConstraint("CK_Bookings_CompletedAt_Matches_Completed_Status", "(\"Status\" = 'Completed' AND \"CompletedAt\" IS NOT NULL) OR (\"Status\" <> 'Completed' AND \"CompletedAt\" IS NULL)");
                    table.CheckConstraint("CK_Bookings_NotCancelled_Has_No_Cancellation_Details", "\"Status\" = 'Cancelled' OR (\"CancellationActor\" IS NULL AND \"CancelledAt\" IS NULL AND \"CancellationReason\" IS NULL)");
                    table.CheckConstraint("CK_Bookings_ProviderResponseAt_Matches_Status", "(\"Status\" = 'Pending' AND \"ProviderResponseAt\" IS NULL) OR (\"Status\" IN ('Accepted', 'Rejected', 'Completed') AND \"ProviderResponseAt\" IS NOT NULL) OR \"Status\" = 'Cancelled'");
                    table.ForeignKey(
                        name: "FK_Bookings_ProviderProfiles_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "ProviderProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_ServiceRequests_ServiceRequestId",
                        column: x => x.ServiceRequestId,
                        principalTable: "ServiceRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_ProviderId_Status",
                table: "Bookings",
                columns: new[] { "ProviderId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_ServiceRequestId",
                table: "Bookings",
                column: "ServiceRequestId");

            migrationBuilder.CreateIndex(
                name: "UX_Bookings_ServiceRequestId_Active",
                table: "Bookings",
                column: "ServiceRequestId",
                unique: true,
                filter: "\"Status\" IN ('Pending', 'Accepted')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Bookings");
        }
    }
}
