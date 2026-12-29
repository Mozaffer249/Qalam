using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Qalam.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOpenGroupCourses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LocationId",
                schema: "course",
                table: "CourseSessions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ScheduledDate",
                schema: "course",
                table: "CourseSessions",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "StartTime",
                schema: "course",
                table: "CourseSessions",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TeachingModeId",
                schema: "course",
                table: "CourseSessions",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "TeacherAvailabilityId",
                schema: "course",
                table: "CourseSchedules",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "CourseGroupSessionId",
                schema: "course",
                table: "CourseSchedules",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConfirmedAt",
                schema: "course",
                table: "Courses",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FormationCancelledAt",
                schema: "course",
                table: "Courses",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GroupFormationStatus",
                schema: "course",
                table: "Courses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsOpenGroup",
                schema: "course",
                table: "Courses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MinStudents",
                schema: "course",
                table: "Courses",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RegistrationDeadline",
                schema: "course",
                table: "Courses",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CourseGroupSessions",
                schema: "course",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    CourseSessionId = table.Column<int>(type: "int", nullable: true),
                    SessionNumber = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<TimeSpan>(type: "time", nullable: false),
                    DurationMinutes = table.Column<int>(type: "int", nullable: false),
                    TeachingModeId = table.Column<int>(type: "int", nullable: false),
                    LocationId = table.Column<int>(type: "int", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TeacherNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    TeacherAttendanceStatus = table.Column<int>(type: "int", nullable: false),
                    TeacherJoinedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TeacherLeftAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TeacherInRoom = table.Column<bool>(type: "bit", nullable: false),
                    CancellationReason = table.Column<int>(type: "int", nullable: true),
                    PolicyCaseId = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseGroupSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CourseGroupSessions_CourseSessions_CourseSessionId",
                        column: x => x.CourseSessionId,
                        principalSchema: "course",
                        principalTable: "CourseSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.NoAction);
                    table.ForeignKey(
                        name: "FK_CourseGroupSessions_Courses_CourseId",
                        column: x => x.CourseId,
                        principalSchema: "course",
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CourseGroupSessions_Locations_LocationId",
                        column: x => x.LocationId,
                        principalSchema: "common",
                        principalTable: "Locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CourseGroupSessions_TeachingModes_TeachingModeId",
                        column: x => x.TeachingModeId,
                        principalSchema: "teaching",
                        principalTable: "TeachingModes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CourseSchedules_CourseGroupSessionId",
                schema: "course",
                table: "CourseSchedules",
                column: "CourseGroupSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseGroupSessions_CourseId",
                schema: "course",
                table: "CourseGroupSessions",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseGroupSessions_CourseSessionId",
                schema: "course",
                table: "CourseGroupSessions",
                column: "CourseSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseGroupSessions_Date",
                schema: "course",
                table: "CourseGroupSessions",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_CourseGroupSessions_LocationId",
                schema: "course",
                table: "CourseGroupSessions",
                column: "LocationId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseGroupSessions_Status",
                schema: "course",
                table: "CourseGroupSessions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_CourseGroupSessions_TeachingModeId",
                schema: "course",
                table: "CourseGroupSessions",
                column: "TeachingModeId");

            migrationBuilder.AddForeignKey(
                name: "FK_CourseSchedules_CourseGroupSessions_CourseGroupSessionId",
                schema: "course",
                table: "CourseSchedules",
                column: "CourseGroupSessionId",
                principalSchema: "course",
                principalTable: "CourseGroupSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CourseSchedules_CourseGroupSessions_CourseGroupSessionId",
                schema: "course",
                table: "CourseSchedules");

            migrationBuilder.DropTable(
                name: "CourseGroupSessions",
                schema: "course");

            migrationBuilder.DropIndex(
                name: "IX_CourseSchedules_CourseGroupSessionId",
                schema: "course",
                table: "CourseSchedules");

            migrationBuilder.DropColumn(
                name: "LocationId",
                schema: "course",
                table: "CourseSessions");

            migrationBuilder.DropColumn(
                name: "ScheduledDate",
                schema: "course",
                table: "CourseSessions");

            migrationBuilder.DropColumn(
                name: "StartTime",
                schema: "course",
                table: "CourseSessions");

            migrationBuilder.DropColumn(
                name: "TeachingModeId",
                schema: "course",
                table: "CourseSessions");

            migrationBuilder.DropColumn(
                name: "CourseGroupSessionId",
                schema: "course",
                table: "CourseSchedules");

            migrationBuilder.DropColumn(
                name: "ConfirmedAt",
                schema: "course",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "FormationCancelledAt",
                schema: "course",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "GroupFormationStatus",
                schema: "course",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "IsOpenGroup",
                schema: "course",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "MinStudents",
                schema: "course",
                table: "Courses");

            migrationBuilder.DropColumn(
                name: "RegistrationDeadline",
                schema: "course",
                table: "Courses");

            migrationBuilder.AlterColumn<int>(
                name: "TeacherAvailabilityId",
                schema: "course",
                table: "CourseSchedules",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
