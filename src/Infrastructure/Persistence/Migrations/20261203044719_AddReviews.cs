// <copyright file="20261203044719_AddReviews.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LocalService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Reviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                    Rating = table.Column<int>(type: "integer", nullable: true),
                    Comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reviews", x => x.Id);
                    table.CheckConstraint("CK_Reviews_Rating_Or_Comment_Required", "\"Rating\" IS NOT NULL OR (\"Comment\" IS NOT NULL AND \"Comment\" ~ '[^[:space:]]')");
                    table.CheckConstraint("CK_Reviews_Rating_Range", "\"Rating\" IS NULL OR \"Rating\" BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_Reviews_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewAnalysisRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReviewId = table.Column<Guid>(type: "uuid", nullable: false),
                    ModelName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ModelVersion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    InputText = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewAnalysisRuns", x => x.Id);
                    table.CheckConstraint("CK_ReviewAnalysisRuns_ProcessedAt_Matches_Status", "(\"Status\" IN ('Pending', 'Processing') AND \"ProcessedAt\" IS NULL) OR (\"Status\" IN ('Completed', 'Failed') AND \"ProcessedAt\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ReviewAnalysisRuns_Reviews_ReviewId",
                        column: x => x.ReviewId,
                        principalTable: "Reviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewAspectSentiments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AnalysisRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    Aspect = table.Column<string>(type: "text", nullable: false),
                    Sentiment = table.Column<string>(type: "text", nullable: false),
                    Confidence = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: true),
                    EvidenceText = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewAspectSentiments", x => x.Id);
                    table.CheckConstraint("CK_ReviewAspectSentiments_Aspect_Valid", "\"Aspect\" IN ('Workmanship', 'Punctuality', 'Communication', 'PriceTransparency')");
                    table.CheckConstraint("CK_ReviewAspectSentiments_Confidence_Range", "\"Confidence\" IS NULL OR \"Confidence\" BETWEEN 0 AND 1");
                    table.CheckConstraint("CK_ReviewAspectSentiments_Sentiment_Valid", "\"Sentiment\" IN ('Positive', 'Negative', 'Neutral')");
                    table.ForeignKey(
                        name: "FK_ReviewAspectSentiments_ReviewAnalysisRuns_AnalysisRunId",
                        column: x => x.AnalysisRunId,
                        principalTable: "ReviewAnalysisRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewAnalysisRuns_ReviewId_CreatedAt",
                table: "ReviewAnalysisRuns",
                columns: new[] { "ReviewId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewAspectSentiments_AnalysisRunId_Aspect",
                table: "ReviewAspectSentiments",
                columns: new[] { "AnalysisRunId", "Aspect" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_BookingId",
                table: "Reviews",
                column: "BookingId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReviewAspectSentiments");

            migrationBuilder.DropTable(
                name: "ReviewAnalysisRuns");

            migrationBuilder.DropTable(
                name: "Reviews");
        }
    }
}
