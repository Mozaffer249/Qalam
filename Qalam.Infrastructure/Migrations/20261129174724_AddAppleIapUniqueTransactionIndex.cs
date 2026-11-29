using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Qalam.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAppleIapUniqueTransactionIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Payments_AppleIap_TransactionId_Unique",
                table: "Payments",
                column: "ProviderTransactionId",
                unique: true,
                filter: "[PaymentProvider] = 'AppleIap' AND [ProviderTransactionId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payments_AppleIap_TransactionId_Unique",
                table: "Payments");
        }
    }
}
