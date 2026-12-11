using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AdaptiveDashboard.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialAdaptiveDashboardSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    IsSystemRole = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                    table.CheckConstraint("CK_AspNetRoles_Code", "\"Code\" IN ('ADMIN', 'LEADERSHIP', 'LECTURER', 'STUDENT')");
                });

            migrationBuilder.CreateTable(
                name: "Widgets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DefaultPriority = table.Column<int>(type: "integer", nullable: false),
                    DefaultSize = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DefaultWidth = table.Column<int>(type: "integer", nullable: false),
                    DefaultHeight = table.Column<int>(type: "integer", nullable: false),
                    Configuration = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "ACTIVE"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Widgets", x => x.Id);
                    table.CheckConstraint("CK_Widgets_DefaultHeight", "\"DefaultHeight\" BETWEEN 1 AND 12");
                    table.CheckConstraint("CK_Widgets_DefaultPriority", "\"DefaultPriority\" >= 1");
                    table.CheckConstraint("CK_Widgets_DefaultWidth", "\"DefaultWidth\" BETWEEN 1 AND 12");
                    table.CheckConstraint("CK_Widgets_Status", "\"Status\" IN ('ACTIVE', 'INACTIVE', 'DEPRECATED')");
                });

            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FullName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Department = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    ActiveRoleId = table.Column<Guid>(type: "uuid", nullable: true),
                    PreferredDashboardMode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "D2"),
                    AnonymizedSubjectCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ResearchConsent = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    ResearchConsentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UserName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: true),
                    SecurityStamp = table.Column<string>(type: "text", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true),
                    PhoneNumber = table.Column<string>(type: "text", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                    table.CheckConstraint("CK_AspNetUsers_PreferredDashboardMode", "\"PreferredDashboardMode\" IN ('D0', 'D1', 'D2')");
                    table.ForeignKey(
                        name: "FK_AspNetUsers_AspNetRoles_ActiveRoleId",
                        column: x => x.ActiveRoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExperimentTasks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TaskCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    TargetWidgetId = table.Column<Guid>(type: "uuid", nullable: true),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Instruction = table.Column<string>(type: "text", nullable: false),
                    ExpectedDurationSeconds = table.Column<int>(type: "integer", nullable: false),
                    DifficultyLevel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperimentTasks", x => x.Id);
                    table.CheckConstraint("CK_ExperimentTasks_DifficultyLevel", "\"DifficultyLevel\" IN ('EASY', 'MEDIUM', 'HARD')");
                    table.CheckConstraint("CK_ExperimentTasks_ExpectedDuration", "\"ExpectedDurationSeconds\" > 0");
                    table.ForeignKey(
                        name: "FK_ExperimentTasks_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExperimentTasks_Widgets_TargetWidgetId",
                        column: x => x.TargetWidgetId,
                        principalTable: "Widgets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "WidgetRolePermissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WidgetId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsAllowed = table.Column<bool>(type: "boolean", nullable: false),
                    IsDefaultForRole = table.Column<bool>(type: "boolean", nullable: false),
                    IsMandatoryForRole = table.Column<bool>(type: "boolean", nullable: false),
                    RolePriorityOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WidgetRolePermissions", x => x.Id);
                    table.CheckConstraint("CK_WidgetRolePermissions_RolePriorityOrder", "\"RolePriorityOrder\" >= 1");
                    table.ForeignKey(
                        name: "FK_WidgetRolePermissions_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WidgetRolePermissions_Widgets_WidgetId",
                        column: x => x.WidgetId,
                        principalTable: "Widgets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AcademicClasses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ClassName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Department = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    CohortYear = table.Column<int>(type: "integer", nullable: false),
                    AdvisorUserId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcademicClasses", x => x.Id);
                    table.CheckConstraint("CK_AcademicClasses_CohortYear", "\"CohortYear\" BETWEEN 2000 AND 2100");
                    table.ForeignKey(
                        name: "FK_AcademicClasses_AspNetUsers_AdvisorUserId",
                        column: x => x.AdvisorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    ProviderKey = table.Column<string>(type: "text", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Courses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CourseCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CourseName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Department = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Credits = table.Column<int>(type: "integer", nullable: false),
                    Semester = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    LecturerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScheduleInfo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Courses", x => x.Id);
                    table.CheckConstraint("CK_Courses_Credits", "\"Credits\" BETWEEN 1 AND 15");
                    table.ForeignKey(
                        name: "FK_Courses_AspNetUsers_LecturerUserId",
                        column: x => x.LecturerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DashboardLayouts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    DashboardMode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    VersionNumber = table.Column<int>(type: "integer", nullable: false),
                    LayoutName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    TriggerSource = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ParentLayoutId = table.Column<Guid>(type: "uuid", nullable: true),
                    GridColumns = table.Column<int>(type: "integer", nullable: false),
                    Metadata = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DashboardLayouts", x => x.Id);
                    table.CheckConstraint("CK_DashboardLayouts_DashboardMode", "\"DashboardMode\" IN ('D0', 'D1', 'D2')");
                    table.CheckConstraint("CK_DashboardLayouts_GridColumns", "\"GridColumns\" BETWEEN 1 AND 24");
                    table.CheckConstraint("CK_DashboardLayouts_TriggerSource", "\"TriggerSource\" IN ('SYSTEM_DEFAULT', 'ROLE_TEMPLATE', 'USER_MANUAL', 'AI_ADAPTATION', 'ROLLBACK')");
                    table.CheckConstraint("CK_DashboardLayouts_VersionNumber", "\"VersionNumber\" >= 1");
                    table.ForeignKey(
                        name: "FK_DashboardLayouts_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DashboardLayouts_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DashboardLayouts_DashboardLayouts_ParentLayoutId",
                        column: x => x.ParentLayoutId,
                        principalTable: "DashboardLayouts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExperimentSubjectMappings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ParticipantCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConsentVerified = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperimentSubjectMappings", x => x.Id);
                    table.UniqueConstraint("AK_ExperimentSubjectMappings_ParticipantCode", x => x.ParticipantCode);
                    table.CheckConstraint("CK_ExperimentSubjectMappings_Consent", "\"ConsentVerified\" = true");
                    table.ForeignKey(
                        name: "FK_ExperimentSubjectMappings_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Recommendations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    WidgetId = table.Column<Guid>(type: "uuid", nullable: false),
                    Score = table.Column<double>(type: "double precision", nullable: false),
                    Rank = table.Column<int>(type: "integer", nullable: false),
                    ModelName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ModelVersion = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    RecommendationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "PENDING"),
                    ContextMetadata = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RespondedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Recommendations", x => x.Id);
                    table.CheckConstraint("CK_Recommendations_ModelName", "\"ModelName\" IN ('PopularityBased', 'RoleBased', 'HybridWeightedRanking', 'GRU4Rec', 'SASRec', 'RoleAwareSASRec')");
                    table.CheckConstraint("CK_Recommendations_Rank", "\"Rank\" > 0");
                    table.CheckConstraint("CK_Recommendations_Status", "\"Status\" IN ('PENDING', 'ACCEPTED', 'REJECTED', 'IGNORED')");
                    table.ForeignKey(
                        name: "FK_Recommendations_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Recommendations_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Recommendations_Widgets_WidgetId",
                        column: x => x.WidgetId,
                        principalTable: "Widgets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserInteractions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SequenceNumber = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    WidgetId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActionType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    DashboardMode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    DwellTimeMs = table.Column<int>(type: "integer", nullable: true),
                    ClientSequence = table.Column<int>(type: "integer", nullable: true),
                    IsResearchEligible = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Metadata = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserInteractions", x => x.Id);
                    table.CheckConstraint("CK_UserInteractions_ActionType", "\"ActionType\" IN ('VIEW', 'CLICK', 'FILTER', 'SEARCH', 'PIN', 'HIDE', 'MOVE', 'RESIZE', 'LIKE', 'DISLIKE')");
                    table.CheckConstraint("CK_UserInteractions_ClientSequence", "\"ClientSequence\" IS NULL OR \"ClientSequence\" >= 0");
                    table.CheckConstraint("CK_UserInteractions_DashboardMode", "\"DashboardMode\" IN ('D0', 'D1', 'D2')");
                    table.CheckConstraint("CK_UserInteractions_DwellTimeMs", "\"DwellTimeMs\" IS NULL OR \"DwellTimeMs\" >= 0");
                    table.CheckConstraint("CK_UserInteractions_OccurredAt_Valid", "\"OccurredAt\" <= \"ReceivedAt\" + INTERVAL '5 minutes'");
                    table.ForeignKey(
                        name: "FK_UserInteractions_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserInteractions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserInteractions_Widgets_WidgetId",
                        column: x => x.WidgetId,
                        principalTable: "Widgets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserPreferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    WidgetId = table.Column<Guid>(type: "uuid", nullable: false),
                    ImplicitScore = table.Column<double>(type: "double precision", nullable: false),
                    ExplicitScore = table.Column<double>(type: "double precision", nullable: true),
                    PreferenceScore = table.Column<double>(type: "double precision", nullable: false),
                    ViewCount = table.Column<int>(type: "integer", nullable: false),
                    MeaningfulInteractionCount = table.Column<int>(type: "integer", nullable: false),
                    LastInteractedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPreferences", x => x.Id);
                    table.CheckConstraint("CK_UserPreferences_MeaningfulCount", "\"MeaningfulInteractionCount\" >= 0");
                    table.CheckConstraint("CK_UserPreferences_ViewCount", "\"ViewCount\" >= 0");
                    table.ForeignKey(
                        name: "FK_UserPreferences_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserPreferences_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserPreferences_Widgets_WidgetId",
                        column: x => x.WidgetId,
                        principalTable: "Widgets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WidgetFeedbacks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    WidgetId = table.Column<Guid>(type: "uuid", nullable: false),
                    FeedbackType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RatingValue = table.Column<int>(type: "integer", nullable: true),
                    Comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WidgetFeedbacks", x => x.Id);
                    table.CheckConstraint("CK_WidgetFeedbacks_FeedbackType", "\"FeedbackType\" IN ('LIKE', 'DISLIKE', 'RATING', 'RESET')");
                    table.CheckConstraint("CK_WidgetFeedbacks_RatingValue", "\"RatingValue\" IS NULL OR (\"RatingValue\" BETWEEN 1 AND 5)");
                    table.ForeignKey(
                        name: "FK_WidgetFeedbacks_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WidgetFeedbacks_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WidgetFeedbacks_Widgets_WidgetId",
                        column: x => x.WidgetId,
                        principalTable: "Widgets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Students",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AcademicClassId = table.Column<Guid>(type: "uuid", nullable: false),
                    Major = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    CurrentGpa = table.Column<double>(type: "double precision", nullable: false),
                    TotalCredits = table.Column<int>(type: "integer", nullable: false),
                    AcademicStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Students", x => x.Id);
                    table.CheckConstraint("CK_Students_AcademicStatus", "\"AcademicStatus\" IN ('NORMAL', 'WARNING', 'HONORS')");
                    table.CheckConstraint("CK_Students_CurrentGpa", "\"CurrentGpa\" BETWEEN 0.0 AND 4.0");
                    table.CheckConstraint("CK_Students_TotalCredits", "\"TotalCredits\" >= 0");
                    table.ForeignKey(
                        name: "FK_Students_AcademicClasses_AcademicClassId",
                        column: x => x.AcademicClassId,
                        principalTable: "AcademicClasses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Students_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Assignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CourseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DueDate = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    MaxScore = table.Column<double>(type: "double precision", nullable: false),
                    WeightPercent = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Assignments", x => x.Id);
                    table.UniqueConstraint("AK_Assignments_Id_CourseId", x => new { x.Id, x.CourseId });
                    table.CheckConstraint("CK_Assignments_MaxScore", "\"MaxScore\" > 0.0");
                    table.CheckConstraint("CK_Assignments_WeightPercent", "\"WeightPercent\" BETWEEN 0.0 AND 100.0");
                    table.ForeignKey(
                        name: "FK_Assignments_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DashboardLayoutItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LayoutId = table.Column<Guid>(type: "uuid", nullable: false),
                    WidgetId = table.Column<Guid>(type: "uuid", nullable: false),
                    PositionX = table.Column<int>(type: "integer", nullable: false),
                    PositionY = table.Column<int>(type: "integer", nullable: false),
                    Width = table.Column<int>(type: "integer", nullable: false),
                    Height = table.Column<int>(type: "integer", nullable: false),
                    DisplayOrder = table.Column<int>(type: "integer", nullable: false),
                    IsVisible = table.Column<bool>(type: "boolean", nullable: false),
                    IsPinned = table.Column<bool>(type: "boolean", nullable: false),
                    CustomSettings = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DashboardLayoutItems", x => x.Id);
                    table.CheckConstraint("CK_DashboardLayoutItems_DisplayOrder", "\"DisplayOrder\" >= 1");
                    table.CheckConstraint("CK_DashboardLayoutItems_Height", "\"Height\" BETWEEN 1 AND 12");
                    table.CheckConstraint("CK_DashboardLayoutItems_PositionX", "\"PositionX\" >= 0");
                    table.CheckConstraint("CK_DashboardLayoutItems_PositionY", "\"PositionY\" >= 0");
                    table.CheckConstraint("CK_DashboardLayoutItems_Width", "\"Width\" BETWEEN 1 AND 12");
                    table.ForeignKey(
                        name: "FK_DashboardLayoutItems_DashboardLayouts_LayoutId",
                        column: x => x.LayoutId,
                        principalTable: "DashboardLayouts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DashboardLayoutItems_Widgets_WidgetId",
                        column: x => x.WidgetId,
                        principalTable: "Widgets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExperimentSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ParticipantCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConditionOrder = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CurrentCondition = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    ModelEvaluated = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SatisfactionScore = table.Column<double>(type: "double precision", nullable: true),
                    SusScore = table.Column<double>(type: "double precision", nullable: true),
                    FeedbackNotes = table.Column<string>(type: "text", nullable: true),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperimentSessions", x => x.Id);
                    table.CheckConstraint("CK_ExperimentSessions_CurrentCondition", "\"CurrentCondition\" IN ('D0', 'D1', 'D2')");
                    table.CheckConstraint("CK_ExperimentSessions_SatisfactionScore", "\"SatisfactionScore\" IS NULL OR (\"SatisfactionScore\" BETWEEN 1.0 AND 5.0)");
                    table.CheckConstraint("CK_ExperimentSessions_Status", "\"Status\" IN ('IN_PROGRESS', 'COMPLETED', 'ABORTED')");
                    table.CheckConstraint("CK_ExperimentSessions_SusScore", "\"SusScore\" IS NULL OR (\"SusScore\" BETWEEN 0.0 AND 100.0)");
                    table.ForeignKey(
                        name: "FK_ExperimentSessions_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExperimentSessions_ExperimentSubjectMappings_ParticipantCode",
                        column: x => x.ParticipantCode,
                        principalTable: "ExperimentSubjectMappings",
                        principalColumn: "ParticipantCode",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RecommendationFeedbacks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RecommendationId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    FeedbackAction = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    RejectionReason = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    InteractionLatencyMs = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecommendationFeedbacks", x => x.Id);
                    table.CheckConstraint("CK_RecommendationFeedbacks_FeedbackAction", "\"FeedbackAction\" IN ('ACCEPTED', 'REJECTED', 'IGNORED', 'UNDO')");
                    table.CheckConstraint("CK_RecommendationFeedbacks_Latency", "\"InteractionLatencyMs\" IS NULL OR \"InteractionLatencyMs\" >= 0");
                    table.ForeignKey(
                        name: "FK_RecommendationFeedbacks_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RecommendationFeedbacks_Recommendations_RecommendationId",
                        column: x => x.RecommendationId,
                        principalTable: "Recommendations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Enrollments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    CourseId = table.Column<Guid>(type: "uuid", nullable: false),
                    AttendanceRate = table.Column<double>(type: "double precision", nullable: false),
                    MidtermScore = table.Column<double>(type: "double precision", nullable: true),
                    FinalScore = table.Column<double>(type: "double precision", nullable: true),
                    TotalScore = table.Column<double>(type: "double precision", nullable: true),
                    LetterGrade = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                    IsPassed = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Enrollments", x => x.Id);
                    table.UniqueConstraint("AK_Enrollments_Id_CourseId", x => new { x.Id, x.CourseId });
                    table.CheckConstraint("CK_Enrollments_AttendanceRate", "\"AttendanceRate\" BETWEEN 0.0 AND 100.0");
                    table.CheckConstraint("CK_Enrollments_FinalScore", "\"FinalScore\" IS NULL OR (\"FinalScore\" BETWEEN 0.0 AND 10.0)");
                    table.CheckConstraint("CK_Enrollments_MidtermScore", "\"MidtermScore\" IS NULL OR (\"MidtermScore\" BETWEEN 0.0 AND 10.0)");
                    table.CheckConstraint("CK_Enrollments_TotalScore", "\"TotalScore\" IS NULL OR (\"TotalScore\" BETWEEN 0.0 AND 10.0)");
                    table.ForeignKey(
                        name: "FK_Enrollments_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Enrollments_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExperimentResults",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ExperimentSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExperimentTaskId = table.Column<Guid>(type: "uuid", nullable: false),
                    DashboardCondition = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    ConditionSequenceIndex = table.Column<int>(type: "integer", nullable: false),
                    DurationMs = table.Column<int>(type: "integer", nullable: false),
                    IsCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    IsSuccessful = table.Column<bool>(type: "boolean", nullable: false),
                    ClickCount = table.Column<int>(type: "integer", nullable: false),
                    InteractionCount = table.Column<int>(type: "integer", nullable: false),
                    RecommendationAcceptedCount = table.Column<int>(type: "integer", nullable: false),
                    UserRating = table.Column<int>(type: "integer", nullable: true),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperimentResults", x => x.Id);
                    table.CheckConstraint("CK_ExperimentResults_ClickCount", "\"ClickCount\" >= 0");
                    table.CheckConstraint("CK_ExperimentResults_Condition", "\"DashboardCondition\" IN ('D0', 'D1', 'D2')");
                    table.CheckConstraint("CK_ExperimentResults_DurationMs", "\"DurationMs\" >= 0");
                    table.CheckConstraint("CK_ExperimentResults_InteractionCount", "\"InteractionCount\" >= 0");
                    table.CheckConstraint("CK_ExperimentResults_SeqIndex", "\"ConditionSequenceIndex\" BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_ExperimentResults_UserRating", "\"UserRating\" IS NULL OR (\"UserRating\" BETWEEN 1 AND 5)");
                    table.ForeignKey(
                        name: "FK_ExperimentResults_ExperimentSessions_ExperimentSessionId",
                        column: x => x.ExperimentSessionId,
                        principalTable: "ExperimentSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExperimentResults_ExperimentTasks_ExperimentTaskId",
                        column: x => x.ExperimentTaskId,
                        principalTable: "ExperimentTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Grades",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    CourseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Score = table.Column<double>(type: "double precision", nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    GradedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Grades", x => x.Id);
                    table.CheckConstraint("CK_Grades_Score", "\"Score\" IS NULL OR \"Score\" >= 0.0");
                    table.CheckConstraint("CK_Grades_Status", "\"Status\" IN ('PENDING', 'SUBMITTED', 'LATE', 'GRADED')");
                    table.ForeignKey(
                        name: "FK_Grades_Assignments_AssignmentId_CourseId",
                        columns: x => new { x.AssignmentId, x.CourseId },
                        principalTable: "Assignments",
                        principalColumns: new[] { "Id", "CourseId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Grades_Enrollments_EnrollmentId_CourseId",
                        columns: x => new { x.EnrollmentId, x.CourseId },
                        principalTable: "Enrollments",
                        principalColumns: new[] { "Id", "CourseId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AcademicClasses_AdvisorUserId",
                table: "AcademicClasses",
                column: "AdvisorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AcademicClasses_ClassCode",
                table: "AcademicClasses",
                column: "ClassCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                table: "AspNetRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoles_Code",
                table: "AspNetRoles",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoles_Name",
                table: "AspNetRoles",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                table: "AspNetUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                table: "AspNetUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                table: "AspNetUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_ActiveRoleId",
                table: "AspNetUsers",
                column: "ActiveRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_AnonymizedSubjectCode",
                table: "AspNetUsers",
                column: "AnonymizedSubjectCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_Email",
                table: "AspNetUsers",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_UserName",
                table: "AspNetUsers",
                column: "UserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Assignments_CourseId",
                table: "Assignments",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_Courses_CourseCode",
                table: "Courses",
                column: "CourseCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Courses_LecturerUserId",
                table: "Courses",
                column: "LecturerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardLayoutItems_LayoutId_WidgetId",
                table: "DashboardLayoutItems",
                columns: new[] { "LayoutId", "WidgetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DashboardLayoutItems_WidgetId",
                table: "DashboardLayoutItems",
                column: "WidgetId");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardLayouts_ActiveUnique",
                table: "DashboardLayouts",
                columns: new[] { "UserId", "RoleId", "DashboardMode" },
                unique: true,
                filter: "\"IsActive\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardLayouts_ParentLayoutId",
                table: "DashboardLayouts",
                column: "ParentLayoutId");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardLayouts_RoleId",
                table: "DashboardLayouts",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardLayouts_UserId_RoleId_DashboardMode_VersionNumber",
                table: "DashboardLayouts",
                columns: new[] { "UserId", "RoleId", "DashboardMode", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_CourseId",
                table: "Enrollments",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_Enrollments_StudentId_CourseId",
                table: "Enrollments",
                columns: new[] { "StudentId", "CourseId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentResults_ExperimentSessionId_ExperimentTaskId_Dash~",
                table: "ExperimentResults",
                columns: new[] { "ExperimentSessionId", "ExperimentTaskId", "DashboardCondition" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentResults_ExperimentTaskId",
                table: "ExperimentResults",
                column: "ExperimentTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentSessions_ParticipantCode",
                table: "ExperimentSessions",
                column: "ParticipantCode");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentSessions_RoleId",
                table: "ExperimentSessions",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentSubjectMappings_ParticipantCode",
                table: "ExperimentSubjectMappings",
                column: "ParticipantCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentSubjectMappings_UserId",
                table: "ExperimentSubjectMappings",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentTasks_RoleId",
                table: "ExperimentTasks",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentTasks_TargetWidgetId",
                table: "ExperimentTasks",
                column: "TargetWidgetId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentTasks_TaskCode",
                table: "ExperimentTasks",
                column: "TaskCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Grades_AssignmentId_CourseId",
                table: "Grades",
                columns: new[] { "AssignmentId", "CourseId" });

            migrationBuilder.CreateIndex(
                name: "IX_Grades_EnrollmentId_AssignmentId",
                table: "Grades",
                columns: new[] { "EnrollmentId", "AssignmentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Grades_EnrollmentId_CourseId",
                table: "Grades",
                columns: new[] { "EnrollmentId", "CourseId" });

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationFeedbacks_RecommendationId",
                table: "RecommendationFeedbacks",
                column: "RecommendationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationFeedbacks_UserId",
                table: "RecommendationFeedbacks",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_BatchId_Rank",
                table: "Recommendations",
                columns: new[] { "BatchId", "Rank" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_RoleId",
                table: "Recommendations",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_UserId_CreatedAt",
                table: "Recommendations",
                columns: new[] { "UserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_WidgetId",
                table: "Recommendations",
                column: "WidgetId");

            migrationBuilder.CreateIndex(
                name: "IX_Students_AcademicClassId",
                table: "Students",
                column: "AcademicClassId");

            migrationBuilder.CreateIndex(
                name: "IX_Students_StudentCode",
                table: "Students",
                column: "StudentCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Students_UserId",
                table: "Students",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_ResearchSequence",
                table: "UserInteractions",
                columns: new[] { "UserId", "RoleId", "OccurredAt", "SequenceNumber" },
                filter: "\"IsResearchEligible\" = true AND \"WidgetId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_Role_OccurredAt",
                table: "UserInteractions",
                columns: new[] { "RoleId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_SequenceNumber",
                table: "UserInteractions",
                column: "SequenceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_Session_Order",
                table: "UserInteractions",
                columns: new[] { "SessionId", "OccurredAt", "ClientSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_User_OccurredAt_Seq",
                table: "UserInteractions",
                columns: new[] { "UserId", "OccurredAt", "SequenceNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_UserInteractions_Widget_OccurredAt",
                table: "UserInteractions",
                columns: new[] { "WidgetId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_RoleId",
                table: "UserPreferences",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_UserId_RoleId_PreferenceScore",
                table: "UserPreferences",
                columns: new[] { "UserId", "RoleId", "PreferenceScore" });

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_UserId_RoleId_WidgetId",
                table: "UserPreferences",
                columns: new[] { "UserId", "RoleId", "WidgetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_WidgetId",
                table: "UserPreferences",
                column: "WidgetId");

            migrationBuilder.CreateIndex(
                name: "IX_WidgetFeedbacks_RoleId",
                table: "WidgetFeedbacks",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_WidgetFeedbacks_UserId_WidgetId_CreatedAt",
                table: "WidgetFeedbacks",
                columns: new[] { "UserId", "WidgetId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WidgetFeedbacks_WidgetId",
                table: "WidgetFeedbacks",
                column: "WidgetId");

            migrationBuilder.CreateIndex(
                name: "IX_WidgetRolePermissions_RoleId_IsAllowed_RolePriorityOrder",
                table: "WidgetRolePermissions",
                columns: new[] { "RoleId", "IsAllowed", "RolePriorityOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_WidgetRolePermissions_WidgetId_RoleId",
                table: "WidgetRolePermissions",
                columns: new[] { "WidgetId", "RoleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Widgets_Category_Status",
                table: "Widgets",
                columns: new[] { "Category", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Widgets_Code",
                table: "Widgets",
                column: "Code",
                unique: true);

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION fn_enforce_active_role_membership()
RETURNS TRIGGER AS $$
BEGIN
    IF NEW.""ActiveRoleId"" IS NOT NULL THEN
        IF NOT EXISTS (
            SELECT 1 FROM ""AspNetUserRoles""
            WHERE ""UserId"" = NEW.""Id"" AND ""RoleId"" = NEW.""ActiveRoleId""
        ) THEN
            RAISE EXCEPTION 'ActiveRoleId (%) is not assigned to UserId (%) in AspNetUserRoles.', NEW.""ActiveRoleId"", NEW.""Id""
                USING ERRCODE = '23503';
        END IF;
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_enforce_active_role_membership
BEFORE INSERT OR UPDATE OF ""ActiveRoleId"" ON ""AspNetUsers""
FOR EACH ROW
EXECUTE FUNCTION fn_enforce_active_role_membership();
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_enforce_active_role_membership ON ""AspNetUsers"";
DROP FUNCTION IF EXISTS fn_enforce_active_role_membership();
");

            migrationBuilder.DropTable(
                name: "AspNetRoleClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserLogins");

            migrationBuilder.DropTable(
                name: "AspNetUserRoles");

            migrationBuilder.DropTable(
                name: "AspNetUserTokens");

            migrationBuilder.DropTable(
                name: "DashboardLayoutItems");

            migrationBuilder.DropTable(
                name: "ExperimentResults");

            migrationBuilder.DropTable(
                name: "Grades");

            migrationBuilder.DropTable(
                name: "RecommendationFeedbacks");

            migrationBuilder.DropTable(
                name: "UserInteractions");

            migrationBuilder.DropTable(
                name: "UserPreferences");

            migrationBuilder.DropTable(
                name: "WidgetFeedbacks");

            migrationBuilder.DropTable(
                name: "WidgetRolePermissions");

            migrationBuilder.DropTable(
                name: "DashboardLayouts");

            migrationBuilder.DropTable(
                name: "ExperimentSessions");

            migrationBuilder.DropTable(
                name: "ExperimentTasks");

            migrationBuilder.DropTable(
                name: "Assignments");

            migrationBuilder.DropTable(
                name: "Enrollments");

            migrationBuilder.DropTable(
                name: "Recommendations");

            migrationBuilder.DropTable(
                name: "ExperimentSubjectMappings");

            migrationBuilder.DropTable(
                name: "Courses");

            migrationBuilder.DropTable(
                name: "Students");

            migrationBuilder.DropTable(
                name: "Widgets");

            migrationBuilder.DropTable(
                name: "AcademicClasses");

            migrationBuilder.DropTable(
                name: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "AspNetRoles");
        }
    }
}
