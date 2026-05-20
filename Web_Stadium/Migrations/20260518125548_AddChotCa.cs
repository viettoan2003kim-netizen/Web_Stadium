using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Web_Stadium.Migrations
{
    /// <inheritdoc />
    public partial class AddChotCa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnhSanBongs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SanBongId = table.Column<int>(type: "int", nullable: false),
                    DuongDan = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    LoaiAnh = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Upload"),
                    ThuTu = table.Column<int>(type: "int", nullable: false),
                    MoTa = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    NgayThem = table.Column<DateTime>(type: "datetime", nullable: false, defaultValueSql: "(getdate())"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnhSanBongs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnhSanBongs_SanBong",
                        column: x => x.SanBongId,
                        principalTable: "SanBongs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ChotCas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StaffId = table.Column<int>(type: "int", nullable: false),
                    NgayCa = table.Column<DateTime>(type: "date", nullable: false),
                    SoDonHoanThanh = table.Column<int>(type: "int", nullable: false),
                    SoDonNoShow = table.Column<int>(type: "int", nullable: false),
                    SoDonSuCo = table.Column<int>(type: "int", nullable: false),
                    DoanhThuCa = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TongCocDaThu = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TienMatHeThong = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TienMatThucThu = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ChenhLech = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    GhiChu = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ThoiGianChot = table.Column<DateTime>(type: "datetime", nullable: false, defaultValueSql: "(getdate())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChotCas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChotCas_Staff",
                        column: x => x.StaffId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnhSanBongs_SanBong",
                table: "AnhSanBongs",
                columns: new[] { "SanBongId", "ThuTu" });

            migrationBuilder.CreateIndex(
                name: "IX_ChotCas_NgayCa",
                table: "ChotCas",
                column: "NgayCa");

            migrationBuilder.CreateIndex(
                name: "IX_ChotCas_StaffId",
                table: "ChotCas",
                column: "StaffId");

            migrationBuilder.CreateIndex(
                name: "UQ_ChotCas_Staff_Ngay",
                table: "ChotCas",
                columns: new[] { "StaffId", "NgayCa" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnhSanBongs");

            migrationBuilder.DropTable(
                name: "ChotCas");
        }
    }
}
