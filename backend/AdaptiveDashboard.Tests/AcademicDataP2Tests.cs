using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using AdaptiveDashboard.Backend.Seeding;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace AdaptiveDashboard.Tests;

public class AcademicDataP2Tests : IAsyncLifetime
{
    // Phase 4.1 (P1-01): test-only signing key, distinct from the compromised legacy key.
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _connectionString;
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private ApplicationDbContext _db = null!;

    public AcademicDataP2Tests()
    {
        _connectionString = TestInfrastructureFixtureHelper.ResolveIsolatedTestConnectionStringOrThrow();
    }

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.Configuration["Jwt:Key"] = TestJwtKey;
        builder.Configuration["Jwt:Issuer"] = TestIssuer;
        builder.Configuration["Jwt:Audience"] = TestAudience;
        builder.Configuration["Jwt:ExpireMinutes"] = "480";

        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(_connectionString));

        builder.Services
            .AddIdentityCore<ApplicationUser>()
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        builder.Services.AddSingleton<ITokenRevocationService, InMemoryTokenRevocationService>();

        builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.RequireHttpsMetadata = false;
            options.SaveToken = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtKey)),
                ValidateIssuer = true,
                ValidIssuer = TestIssuer,
                ValidateAudience = true,
                ValidAudience = TestAudience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,
                NameClaimType = ClaimTypes.NameIdentifier,
                RoleClaimType = ClaimTypes.Role
            };
        });

        builder.Services.AddAuthorization();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(AdaptiveDashboard.Backend.Controllers.AuthController).Assembly);

        builder.Services.AddScoped<AdaptiveDashboardDomainService>();
        builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();
        builder.Services.AddSingleton<IEmailService, NoOpEmailService>();
        builder.Services.AddScoped<ExcelImportService>();
        builder.Services.AddScoped<UserExcelImportService>();

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();

        await _app.StartAsync();

        var scope = _app.Services.CreateScope();
        _db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await AcademicP2Seeder.EnsureSchemaAndSeedAsync(_db);

        var server = _app.Services.GetRequiredService<IServer>();
        var address = server.Features.Get<IServerAddressesFeature>()!.Addresses.First();
        _client = new HttpClient { BaseAddress = new Uri(address) };
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app != null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    private async Task<string> LoginAndGetAccessTokenAsync(string identifier, string password)
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new { usernameOrEmail = identifier, password });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("token").GetString()!;
    }

    [Fact]
    public async Task Test01_Class_CNTTK23M_IsSeededCorrectly()
    {
        var cnttClass = await _db.AcademicClasses
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClassCode == "CNTTK23M");

        Assert.NotNull(cnttClass);
        Assert.Equal("CNTT K23M", cnttClass.ClassName);
        Assert.Equal("Khoa Công nghệ thông tin", cnttClass.Department);
        Assert.Equal(2024, cnttClass.CohortYear);
        Assert.Equal(DatabaseSeeder.Lecturer1UserId, cnttClass.AdvisorUserId);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test02_SixStudents_Of_CNTTK23M_AreSeededWithExactPersonalDetails()
    {
        var expectedStudents = new (string Code, string Name, string Dob, string Gender)[]
        {
            ("DTC245200672", "Nguyễn Anh Tuấn", "06/06/2006", "Nam"),
            ("DTC245200942", "Giàng A Tùng", "01/01/2001", "Nam"),
            ("DTC245200790", "Hoàng Trí Tường", "19/05/2003", "Nam"),
            ("DTC245200457", "Phùng Đức Việt", "29/10/2006", "Nam"),
            ("DTC245200717", "Ma Hoàng Vũ", "01/12/2006", "Nam"),
            ("DTC245200671", "Dương Văn Vương", "21/09/2005", "Nam")
        };

        var dbStudents = await _db.Students
            .AsNoTracking()
            .Include(s => s.User)
            .Include(s => s.AcademicClass)
            .Where(s => s.AcademicClass.ClassCode == "CNTTK23M")
            .ToListAsync();

        Assert.Equal(6, dbStudents.Count);

        foreach (var exp in expectedStudents)
        {
            var found = dbStudents.FirstOrDefault(s => s.StudentCode == exp.Code);
            Assert.NotNull(found);
            Assert.Equal(exp.Name, found.User.FullName);
            Assert.Equal(exp.Dob, found.DateOfBirth);
            Assert.Equal(exp.Gender, found.Gender);
        }
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test03_StudentToClass_And_IdentityUser_Links_AreValid()
    {
        var dbStudents = await _db.Students
            .AsNoTracking()
            .Include(s => s.User)
            .Include(s => s.AcademicClass)
            .Where(s => s.AcademicClass.ClassCode == "CNTTK23M")
            .ToListAsync();

        Assert.Equal(6, dbStudents.Count);

        foreach (var st in dbStudents)
        {
            Assert.Equal("CNTTK23M", st.AcademicClass.ClassCode);
            Assert.NotNull(st.User);
            Assert.True(st.User.IsActive);
            Assert.Equal(DatabaseSeeder.StudentRoleId, st.User.ActiveRoleId);

            var hasRole = await _db.UserRoles
                .AsNoTracking()
                .AnyAsync(ur => ur.UserId == st.UserId && ur.RoleId == DatabaseSeeder.StudentRoleId);
            Assert.True(hasRole);
        }
    }

    [Fact]
    public async Task Test04_FiveCoreCourses_IT001_To_IT005_AreSeeded()
    {
        var expectedCourses = new Dictionary<string, string>
        {
            ["IT001"] = "Lập trình hướng đối tượng",
            ["IT002"] = "Cơ sở dữ liệu",
            ["IT003"] = "Mạng máy tính",
            ["IT004"] = "Phát triển ứng dụng Web",
            ["IT005"] = "Phân tích thiết kế hệ thống"
        };

        var courses = await _db.Courses
            .AsNoTracking()
            .Where(c => expectedCourses.Keys.Contains(c.CourseCode))
            .ToListAsync();

        Assert.Equal(5, courses.Count);
        foreach (var (code, name) in expectedCourses)
        {
            var c = courses.First(x => x.CourseCode == code);
            Assert.Equal(name, c.CourseName);
            Assert.Equal(3, c.Credits);
            Assert.Equal("2024-2", c.Semester);
        }
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test05_Enrollments_LinkAllSixStudents_To_FiveCourses()
    {
        var coreCodes = new[] { "IT001", "IT002", "IT003", "IT004", "IT005" };
        var enrollments = await _db.Enrollments
            .AsNoTracking()
            .Include(e => e.Student)
                .ThenInclude(s => s.AcademicClass)
            .Include(e => e.Course)
            .Where(e => e.Student.AcademicClass.ClassCode == "CNTTK23M" && coreCodes.Contains(e.Course.CourseCode))
            .ToListAsync();

        Assert.Equal(30, enrollments.Count);
        Assert.All(enrollments, e =>
        {
            Assert.NotNull(e.TotalScore);
            Assert.True(e.IsPassed);
        });
    }

    [Fact]
    public async Task Test06_Grades_And_GPA_DuongVanVuong_HasHighestAchievementInClass()
    {
        var students = await _db.Students
            .AsNoTracking()
            .Include(s => s.User)
            .Include(s => s.AcademicClass)
            .Include(s => s.Enrollments)
                .ThenInclude(e => e.Course)
            .Where(s => s.AcademicClass.ClassCode == "CNTTK23M")
            .ToListAsync();

        var vuong = students.FirstOrDefault(s => s.StudentCode == "DTC245200671");
        Assert.NotNull(vuong);
        Assert.Equal("Dương Văn Vương", vuong.User.FullName);

        var vuongScores = vuong.Enrollments.ToDictionary(e => e.Course.CourseCode, e => e.TotalScore!.Value);
        Assert.Equal(9.5, vuongScores["IT001"]);
        Assert.Equal(9.0, vuongScores["IT002"]);
        Assert.Equal(9.5, vuongScores["IT003"]);
        Assert.Equal(9.0, vuongScores["IT004"]);
        Assert.Equal(9.5, vuongScores["IT005"]);

        var (gpa4, gpa10, credits, status) = AcademicP2Seeder.CalculateStudentGpa(
            vuong.Enrollments.Select(e => (e.TotalScore!.Value, e.Course.Credits)));

        Assert.Equal(9.30, gpa10);
        Assert.Equal(3.88, gpa4);
        Assert.Equal(15, credits);
        Assert.Equal(AcademicStatuses.Honors, status);

        // Verify Dương Văn Vương has strictly the highest GPA in class CNTTK23M
        foreach (var other in students.Where(s => s.StudentCode != "DTC245200671"))
        {
            var (otherGpa4, otherGpa10, _, _) = AcademicP2Seeder.CalculateStudentGpa(
                other.Enrollments.Select(e => (e.TotalScore!.Value, e.Course.Credits)));
            Assert.True(gpa10 > otherGpa10);
            Assert.True(gpa4 > otherGpa4);
        }
    }

    [Fact]
    public async Task Test07_WeeklySchedule_StartsFromMonday_T2_To_T6_WithNoConflicts()
    {
        var schedules = await _db.TeachingSchedules
            .AsNoTracking()
            .Include(s => s.Course)
            .Include(s => s.AcademicClass)
            .Where(s => s.AcademicClass.ClassCode == "CNTTK23M" && s.Semester == "2024-2")
            .OrderBy(s => s.DayOrder)
            .ThenBy(s => s.StartTime)
            .ToListAsync();

        Assert.Equal(6, schedules.Count);
        Assert.Equal("T2", schedules[0].DayOfWeekCode);
        Assert.Equal("Sáng", schedules[0].SessionPeriod);
        Assert.Equal("Lập trình hướng đối tượng", schedules[0].SessionTitle);

        Assert.Equal("T2", schedules[1].DayOfWeekCode);
        Assert.Equal("Chiều", schedules[1].SessionPeriod);
        Assert.Equal("Cơ sở dữ liệu", schedules[1].SessionTitle);

        Assert.Equal("T3", schedules[2].DayOfWeekCode);
        Assert.Equal("Mạng máy tính", schedules[2].SessionTitle);

        Assert.Equal("T4", schedules[3].DayOfWeekCode);
        Assert.Equal("Phát triển ứng dụng Web", schedules[3].SessionTitle);

        Assert.Equal("T5", schedules[4].DayOfWeekCode);
        Assert.Equal("Phân tích thiết kế hệ thống", schedules[4].SessionTitle);

        Assert.Equal("T6", schedules[5].DayOfWeekCode);
        Assert.Equal("Thực hành cơ sở dữ liệu", schedules[5].SessionTitle);

        // Verify zero room or lecturer conflicts in any (DayOfWeekCode, SessionPeriod) slot
        var roomSlots = schedules.Select(s => $"{s.Room}_{s.DayOfWeekCode}_{s.SessionPeriod}").ToList();
        Assert.Equal(roomSlots.Count, roomSlots.Distinct().Count());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test08_LeaderApi_CanAccessFullOverview_Statistics_Classes_And_Students()
    {
        var token = await LoginAndGetAccessTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var ovResp = await _client.GetAsync("/api/dashboard/overview?classCode=CNTTK23M");
        Assert.Equal(HttpStatusCode.OK, ovResp.StatusCode);
        var ovJson = await ovResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(6, ovJson.GetProperty("kpis").GetProperty("totalStudents").GetInt32());
        Assert.Equal("DTC245200671", ovJson.GetProperty("topStudents")[0].GetProperty("studentCode").GetString());

        var statResp = await _client.GetAsync("/api/dashboard/statistics?classCode=CNTTK23M");
        Assert.Equal(HttpStatusCode.OK, statResp.StatusCode);
        var statJson = await statResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(30, statJson.GetProperty("totalEnrollments").GetInt32());

        var classesResp = await _client.GetAsync("/api/classes");
        Assert.Equal(HttpStatusCode.OK, classesResp.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test09_LecturerApi_CanAccessAssignedCourses_Schedules_And_Assignments()
    {
        var token = await LoginAndGetAccessTokenAsync("lecturer1.demo", "DemoPass_lecturer1.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var coursesResp = await _client.GetAsync("/api/courses?classCode=CNTTK23M");
        Assert.Equal(HttpStatusCode.OK, coursesResp.StatusCode);
        var coursesJson = await coursesResp.Content.ReadFromJsonAsync<JsonElement>();
        var items = coursesJson.GetProperty("items").EnumerateArray().ToList();
        // Lecturer 1 teaches IT001, IT002, IT004 in CNTTK23M
        Assert.Equal(3, items.Count);

        var schResp = await _client.GetAsync("/api/schedules/my");
        Assert.Equal(HttpStatusCode.OK, schResp.StatusCode);
        var schJson = await schResp.Content.ReadFromJsonAsync<JsonElement>();
        // Lecturer 1 teaches 4 sessions (IT001 T2 Sáng, IT002 T2 Chiều, IT004 T4 Chiều, IT002 T6 Sáng)
        Assert.Equal(4, schJson.GetProperty("totalCount").GetInt32());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test10_StudentApi_DuongVanVuong_SeesOwnProfile_Courses_Grades_Gpa_And_MondaySchedule()
    {
        var token = await LoginAndGetAccessTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var profileResp = await _client.GetAsync("/api/students/DTC245200671/profile");
        Assert.Equal(HttpStatusCode.OK, profileResp.StatusCode);
        var profileJson = await profileResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Dương Văn Vương", profileJson.GetProperty("fullName").GetString());
        Assert.Equal("21/09/2005", profileJson.GetProperty("dateOfBirth").GetString());
        Assert.Equal("CNTTK23M", profileJson.GetProperty("classCode").GetString());
        Assert.Equal(3.88, profileJson.GetProperty("currentGpa").GetDouble());
        Assert.Equal(9.30, profileJson.GetProperty("gpa10").GetDouble());
        Assert.Equal(5, profileJson.GetProperty("enrollments").GetArrayLength());
        Assert.Equal(6, profileJson.GetProperty("schedules").GetArrayLength());
        Assert.Equal("T2", profileJson.GetProperty("schedules")[0].GetProperty("dayOfWeekCode").GetString());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test11_Student_CannotViewAnotherStudentsProfileOrGrades_Returns403()
    {
        var token = await LoginAndGetAccessTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var otherProfileResp = await _client.GetAsync("/api/students/DTC245200672/profile");
        Assert.Equal(HttpStatusCode.Forbidden, otherProfileResp.StatusCode);

        var otherGradesResp = await _client.GetAsync("/api/grades?studentCode=DTC245200672");
        Assert.Equal(HttpStatusCode.Forbidden, otherGradesResp.StatusCode);

        var otherDashGradesResp = await _client.GetAsync("/api/dashboard/grades?studentCode=DTC245200672");
        Assert.Equal(HttpStatusCode.Forbidden, otherDashGradesResp.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test12_Lecturer_CannotViewUnassignedClassOrCourse_Returns403()
    {
        // lecturer2.demo teaches IT003 & IT005 in CNTTK23M, and does NOT advise or teach KTPMK23A or IT001
        var token = await LoginAndGetAccessTokenAsync("lecturer2.demo", "DemoPass_lecturer2.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var unassignedClassResp = await _client.GetAsync("/api/classes/KTPMK23A");
        Assert.Equal(HttpStatusCode.Forbidden, unassignedClassResp.StatusCode);

        var unassignedStudentsResp = await _client.GetAsync("/api/students?classCode=KTPMK23A");
        Assert.Equal(HttpStatusCode.Forbidden, unassignedStudentsResp.StatusCode);

        var unassignedCourseGradesResp = await _client.GetAsync("/api/grades?courseCode=IT001");
        Assert.Equal(HttpStatusCode.Forbidden, unassignedCourseGradesResp.StatusCode);

        var unassignedOverviewResp = await _client.GetAsync("/api/dashboard/overview?classCode=KTPMK23A");
        Assert.Equal(HttpStatusCode.Forbidden, unassignedOverviewResp.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test13_DashboardApis_ProvideCompleteWidgetData_W01_To_W15()
    {
        var token = await LoginAndGetAccessTokenAsync("DTC245200671", "DemoPass_DTC245200671_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var ovResp = await _client.GetAsync("/api/dashboard/overview");
        Assert.Equal(HttpStatusCode.OK, ovResp.StatusCode);
        var ovJson = await ovResp.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(ovJson.TryGetProperty("kpis", out _));
        Assert.True(ovJson.TryGetProperty("studentProfile", out var sp) && sp.ValueKind == JsonValueKind.Object);
        Assert.Equal(1, sp.GetProperty("classRank").GetInt32());
        Assert.True(ovJson.TryGetProperty("schedules", out var sch) && sch.GetArrayLength() == 6);
        Assert.True(ovJson.TryGetProperty("notifications", out var notif) && notif.GetArrayLength() >= 3);

        var asgResp = await _client.GetAsync("/api/dashboard/assignments");
        Assert.Equal(HttpStatusCode.OK, asgResp.StatusCode);
        var asgJson = await asgResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(10, asgJson.GetProperty("totalCount").GetInt32());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test14_EmptyState_WhenFilteringByClassWithZeroStudents_ReturnsEmptyCollectionCleanly()
    {
        var token = await LoginAndGetAccessTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var studentsResp = await _client.GetAsync("/api/students?classCode=KTPMK23A");
        Assert.Equal(HttpStatusCode.OK, studentsResp.StatusCode);
        var studentsJson = await studentsResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, studentsJson.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, studentsJson.GetProperty("items").GetArrayLength());

        var ovResp = await _client.GetAsync("/api/dashboard/overview?classCode=KTPMK23A");
        Assert.Equal(HttpStatusCode.OK, ovResp.StatusCode);
        var ovJson = await ovResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, ovJson.GetProperty("kpis").GetProperty("totalStudents").GetInt32());
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task Test15_IdempotentSeeding_RunningSeederMultipleTimes_CreatesZeroDuplicates()
    {
        await AcademicP2Seeder.EnsureSchemaAndSeedAsync(_db);
        await AcademicP2Seeder.EnsureSchemaAndSeedAsync(_db);
        await AcademicP2Seeder.EnsureSchemaAndSeedAsync(_db);

        var studentCount = await _db.Students
            .AsNoTracking()
            .CountAsync(s => s.AcademicClass.ClassCode == "CNTTK23M");
        var scheduleCount = await _db.TeachingSchedules
            .AsNoTracking()
            .CountAsync(s => s.AcademicClass.ClassCode == "CNTTK23M" && s.Semester == "2024-2");
        var enrollmentCount = await _db.Enrollments
            .AsNoTracking()
            .CountAsync(e => e.Student.AcademicClass.ClassCode == "CNTTK23M");

        Assert.Equal(6, studentCount);
        Assert.Equal(6, scheduleCount);
        Assert.Equal(30, enrollmentCount);
    }
}
