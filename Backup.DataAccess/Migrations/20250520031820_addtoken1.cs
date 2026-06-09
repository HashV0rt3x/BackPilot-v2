using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backup.Database.Migrations
{
    /// <inheritdoc />
    public partial class addtoken1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Key",
                table: "Tokens");

            migrationBuilder.RenameColumn(
                name: "UserId",
                table: "Tokens",
                newName: "UsersId");

            migrationBuilder.CreateIndex(
                name: "IX_Tokens_UsersId",
                table: "Tokens",
                column: "UsersId");

            migrationBuilder.AddForeignKey(
                name: "FK_Tokens_Users_UsersId",
                table: "Tokens",
                column: "UsersId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tokens_Users_UsersId",
                table: "Tokens");

            migrationBuilder.DropIndex(
                name: "IX_Tokens_UsersId",
                table: "Tokens");

            migrationBuilder.RenameColumn(
                name: "UsersId",
                table: "Tokens",
                newName: "UserId");

            migrationBuilder.AddColumn<Guid>(
                name: "Key",
                table: "Tokens",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));
        }
    }
}
