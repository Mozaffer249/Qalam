using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Qalam.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEducationPackages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PackageSubscriptionId",
                schema: "course",
                table: "Enrollments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EducationPackages",
                schema: "course",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DescriptionAr = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DescriptionEn = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OriginalPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    SaleStartsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SaleEndsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    StudyDays = table.Column<int>(type: "int", nullable: false),
                    AllowsGroup = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EducationPackages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EducationPackageItems",
                schema: "course",
                columns: table => new
                {
                    EducationPackageId = table.Column<int>(type: "int", nullable: false),
                    SubjectId = table.Column<int>(type: "int", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EducationPackageItems", x => new { x.EducationPackageId, x.SubjectId });
                    table.ForeignKey(
                        name: "FK_EducationPackageItems_Courses_CourseId",
                        column: x => x.CourseId,
                        principalSchema: "course",
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EducationPackageItems_EducationPackages_EducationPackageId",
                        column: x => x.EducationPackageId,
                        principalSchema: "course",
                        principalTable: "EducationPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EducationPackageItems_Subjects_SubjectId",
                        column: x => x.SubjectId,
                        principalSchema: "education",
                        principalTable: "Subjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PackageSubscriptions",
                schema: "course",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EducationPackageId = table.Column<int>(type: "int", nullable: false),
                    PayerUserId = table.Column<int>(type: "int", nullable: false),
                    PrimaryStudentId = table.Column<int>(type: "int", nullable: false),
                    CheckoutKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    OfferSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    PaymentDeadline = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ActivatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StudyEndsAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ActivatedPaymentId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PackageSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PackageSubscriptions_EducationPackages_EducationPackageId",
                        column: x => x.EducationPackageId,
                        principalSchema: "course",
                        principalTable: "EducationPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PackageSubscriptions_Payments_ActivatedPaymentId",
                        column: x => x.ActivatedPaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PackageSubscriptions_Students_PrimaryStudentId",
                        column: x => x.PrimaryStudentId,
                        principalSchema: "student",
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PackageSubscriptions_Users_PayerUserId",
                        column: x => x.PayerUserId,
                        principalSchema: "security",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_PackageSubscriptionId",
                schema: "course",
                table: "Enrollments",
                column: "PackageSubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_EducationPackageItems_CourseId",
                schema: "course",
                table: "EducationPackageItems",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_EducationPackageItems_EducationPackageId_CourseId",
                schema: "course",
                table: "EducationPackageItems",
                columns: new[] { "EducationPackageId", "CourseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EducationPackageItems_SubjectId",
                schema: "course",
                table: "EducationPackageItems",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_EducationPackages_IsDeleted_IsActive_SaleEndsAt",
                schema: "course",
                table: "EducationPackages",
                columns: new[] { "IsDeleted", "IsActive", "SaleEndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PackageSubscriptions_ActivatedPaymentId",
                schema: "course",
                table: "PackageSubscriptions",
                column: "ActivatedPaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_PackageSubscriptions_EducationPackageId_Status",
                schema: "course",
                table: "PackageSubscriptions",
                columns: new[] { "EducationPackageId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PackageSubscriptions_PayerUserId_CheckoutKey",
                schema: "course",
                table: "PackageSubscriptions",
                columns: new[] { "PayerUserId", "CheckoutKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PackageSubscriptions_PrimaryStudentId",
                schema: "course",
                table: "PackageSubscriptions",
                column: "PrimaryStudentId");

            migrationBuilder.CreateIndex(
                name: "IX_PackageSubscriptions_Status_PaymentDeadline",
                schema: "course",
                table: "PackageSubscriptions",
                columns: new[] { "Status", "PaymentDeadline" });

            migrationBuilder.AddForeignKey(
                name: "FK_Enrollments_PackageSubscriptions_PackageSubscriptionId",
                schema: "course",
                table: "Enrollments",
                column: "PackageSubscriptionId",
                principalSchema: "course",
                principalTable: "PackageSubscriptions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Enrollments_PackageSubscriptions_PackageSubscriptionId",
                schema: "course",
                table: "Enrollments");

            migrationBuilder.DropTable(
                name: "EducationPackageItems",
                schema: "course");

            migrationBuilder.DropTable(
                name: "PackageSubscriptions",
                schema: "course");

            migrationBuilder.DropTable(
                name: "EducationPackages",
                schema: "course");

            migrationBuilder.DropIndex(
                name: "IX_Enrollments_PackageSubscriptionId",
                schema: "course",
                table: "Enrollments");

            migrationBuilder.DropColumn(
                name: "PackageSubscriptionId",
                schema: "course",
                table: "Enrollments");
        }
    }
}
