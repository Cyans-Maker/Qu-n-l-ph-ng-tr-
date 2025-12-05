using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QLPT.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRoomPendingRequest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PendingRequest",
                table: "Rooms",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PendingRequest",
                table: "Rooms");
        }
    }
}
