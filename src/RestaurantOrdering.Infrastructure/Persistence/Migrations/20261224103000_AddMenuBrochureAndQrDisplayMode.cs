using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantOrdering.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMenuBrochureAndQrDisplayMode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "QrDisplayMode",
                table: "RestaurantSettings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "MenuBrochures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    RestaurantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Subtitle = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    FooterText = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ThemeKey = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PrimaryColorHex = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    AccentColorHex = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    LayoutStyle = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ShowLogo = table.Column<bool>(type: "boolean", nullable: false),
                    ShowPrices = table.Column<bool>(type: "boolean", nullable: false),
                    ShowDescriptions = table.Column<bool>(type: "boolean", nullable: false),
                    ShowDietaryBadges = table.Column<bool>(type: "boolean", nullable: false),
                    ShowItemImages = table.Column<bool>(type: "boolean", nullable: false),
                    UseUploadedAsset = table.Column<bool>(type: "boolean", nullable: false),
                    UploadedAssetUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UploadedAssetContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UploadedAssetFileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    DraftSectionsJson = table.Column<string>(type: "jsonb", nullable: true),
                    PublishedSectionsJson = table.Column<string>(type: "jsonb", nullable: true),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MenuBrochures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MenuBrochures_Restaurants_RestaurantId",
                        column: x => x.RestaurantId,
                        principalTable: "Restaurants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MenuBrochures_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MenuBrochures_RestaurantId",
                table: "MenuBrochures",
                column: "RestaurantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MenuBrochures_TenantId_IsPublished",
                table: "MenuBrochures",
                columns: new[] { "TenantId", "IsPublished" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MenuBrochures");

            migrationBuilder.DropColumn(
                name: "QrDisplayMode",
                table: "RestaurantSettings");
        }
    }
}
