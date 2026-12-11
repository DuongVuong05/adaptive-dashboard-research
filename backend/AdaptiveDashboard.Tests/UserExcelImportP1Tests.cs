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
using ClosedXML.Excel;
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

public class UserExcelImportP1Tests : IAsyncLifetime
{
    // Phase 4.1 (P1-01): test-only signing key, distinct from the compromised legacy key.
    private const string TestJwtKey = TestInfrastructureFixtureHelper.TestOnlyJwtKey;
    private const string TestIssuer = "AdaptiveDashboardResearch.Api";
    private const string TestAudience = "AdaptiveDashboardResearch.Client";

    private readonly string _connectionString;
    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private ApplicationDbContext _db = null!;

    // Ephemeral test fixtures cleaned up in DisposeAsync so zero data changes persist in DB
    private readonly Guid _tempClassId = Guid.Parse("88888888-0000-0000-0000-000000000001");
    private const string TempExistingClassCode = "CLS_P1_VALID_01";
    private readonly Guid _tempStudentCallerId = Guid.Parse("88888888-0000-0000-0000-000000000002");
    private readonly string _tempStudentCallerPassword = $"TmpP1Stu_{Guid.NewGuid():N}!A1";

    public UserExcelImportP1Tests()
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
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequireDigit = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.User.RequireUniqueEmail = true;
            })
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

            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
                    if (!string.IsNullOrWhiteSpace(authHeader) &&
                        authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                    {
                        context.Token = authHeader["Bearer ".Length..].Trim();
                    }
                    return Task.CompletedTask;
                },
                OnTokenValidated = async context =>
                {
                    var revocationService = context.HttpContext.RequestServices.GetRequiredService<ITokenRevocationService>();
                    var jti = context.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
                    if (revocationService.IsRevoked(jti))
                    {
                        context.Fail("Revoked token.");
                        return;
                    }

                    if (context.Principal == null || !context.Principal.TryGetAuthenticatedUserId(out var userId))
                    {
                        context.Fail("Invalid user id.");
                        return;
                    }

                    var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                    var roleCode = context.Principal.GetRequiredRoleCode();

                    var isValidActiveUserRole = await (from u in db.Users.AsNoTracking()
                                                       join ur in db.UserRoles.AsNoTracking() on u.Id equals ur.UserId
                                                       join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                                       where u.Id == userId && u.IsActive && r.Code == roleCode
                                                       select u.Id)
                                                      .AnyAsync(context.HttpContext.RequestAborted);

                    if (!isValidActiveUserRole)
                    {
                        context.Fail("User or role inactive.");
                    }
                }
            };
        });

        builder.Services.AddAuthorization();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(Program).Assembly);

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

        var server = _app.Services.GetRequiredService<IServer>();
        var addressFeature = server.Features.Get<IServerAddressesFeature>();
        var baseAddress = addressFeature!.Addresses.First();

        _client = new HttpClient { BaseAddress = new Uri(baseAddress) };

        var dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(_connectionString)
            .Options;
        _db = new ApplicationDbContext(dbOptions);

        await SetupTemporaryFixturesAsync();
    }

    private async Task SetupTemporaryFixturesAsync()
    {
        await CleanupTemporaryFixturesAsync();

        var tempClass = new AcademicClass
        {
            Id = _tempClassId,
            ClassCode = TempExistingClassCode,
            ClassName = "Temporary P1 Test Class",
            Department = "FAC_IT",
            CohortYear = 2024,
            AdvisorUserId = DatabaseSeeder.Lecturer1UserId
        };
        _db.AcademicClasses.Add(tempClass);

        var hasher = new PasswordHasher<ApplicationUser>();
        var stuCaller = new ApplicationUser
        {
            Id = _tempStudentCallerId,
            UserName = "p1.temp.student.caller",
            NormalizedUserName = "P1.TEMP.STUDENT.CALLER",
            Email = "p1.temp.student.caller@demo.edu.vn",
            NormalizedEmail = "P1.TEMP.STUDENT.CALLER@DEMO.EDU.VN",
            EmailConfirmed = true,
            FullName = "P1 Temp Student Caller",
            Department = "FAC_IT",
            ActiveRoleId = null,
            PreferredDashboardMode = DashboardModes.D2RoleAndBehavior,
            IsActive = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        stuCaller.PasswordHash = hasher.HashPassword(stuCaller, _tempStudentCallerPassword);
        _db.Users.Add(stuCaller);
        await _db.SaveChangesAsync();

        _db.UserRoles.Add(new ApplicationUserRole
        {
            UserId = _tempStudentCallerId,
            RoleId = DatabaseSeeder.StudentRoleId,
            AssignedAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();

        stuCaller.ActiveRoleId = DatabaseSeeder.StudentRoleId;
        await _db.SaveChangesAsync();
    }

    private async Task CleanupTemporaryFixturesAsync()
    {
        await _db.Database.ExecuteSqlRawAsync(
            """
            DELETE FROM "Students" WHERE "StudentCode" LIKE 'P1_IMP_%';
            DELETE FROM "AspNetUserRoles" WHERE "UserId" IN (SELECT "Id" FROM "AspNetUsers" WHERE "UserName" LIKE 'P1_IMP_%' OR "UserName" LIKE 'p1_imp_%');
            DELETE FROM "AspNetUsers" WHERE "UserName" LIKE 'P1_IMP_%' OR "UserName" LIKE 'p1_imp_%';
            DELETE FROM "AspNetUserRoles" WHERE "UserId" = {0};
            DELETE FROM "AspNetUsers" WHERE "Id" = {0};
            DELETE FROM "AcademicClasses" WHERE "Id" = {1};
            """,
            _tempStudentCallerId,
            _tempClassId);
    }

    public async Task DisposeAsync()
    {
        try
        {
            await CleanupTemporaryFixturesAsync();
        }
        finally
        {
            await _db.DisposeAsync();
            _client.Dispose();
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    private static byte[] CreateExcelBytes(
        string[] headers,
        IEnumerable<string?[]> rows,
        string sheetName = "Users")
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetName);
        for (int c = 0; c < headers.Length; c++)
        {
            ws.Cell(1, c + 1).Value = headers[c];
        }

        int rIdx = 2;
        foreach (var row in rows)
        {
            for (int c = 0; c < row.Length; c++)
            {
                ws.Cell(rIdx, c + 1).Value = row[c] ?? string.Empty;
            }
            rIdx++;
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static MultipartFormDataContent BuildMultipartExcelContent(
        byte[] fileBytes,
        string fileName = "users.xlsx",
        string contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(fileBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", fileName);
        return form;
    }

    private async Task<string> GetAdminTokenAsync() =>
        await LoginAndGetTokenAsync("sysadmin", "DemoPass_sysadmin_2026!");

    private async Task<string> LoginAndGetTokenAsync(string usernameOrEmail, string password)
    {
        var res = await _client.PostAsJsonAsync("/api/auth/login", new { usernameOrEmail, password });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("token").GetString()!;
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_01_Upload_Valid_Excel_File_ShouldSucceed()
    {
        var adminToken = await GetAdminTokenAsync();
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role", "ClassCode", "FacultyCode", "ParticipantCode"],
            [
                ["P1_IMP_SV01", "Nguyễn Văn An", "p1_imp_sv01@demo.edu.vn", "Student", TempExistingClassCode, "FAC_IT", "EXP_P1_001"]
            ]);

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<UserImportPreviewResponseDto>();
        Assert.NotNull(body);
        Assert.True(body.CanConfirm);
        Assert.Equal(1, body.TotalRows);
        Assert.Equal(1, body.ValidRows);
        Assert.Equal(0, body.InvalidRows);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_02_Upload_NonExcel_File_ShouldBeRejectedWith400()
    {
        var adminToken = await GetAdminTokenAsync();
        var fakeBytes = Encoding.UTF8.GetBytes("UserCode,FullName,Email,Role\nSV01,Test,test@edu.vn,Student");

        // Case A: Wrong extension (.csv)
        using var reqCsv = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(fakeBytes, "users.csv", "text/csv")
        };
        reqCsv.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var resCsv = await _client.SendAsync(reqCsv);
        Assert.Equal(HttpStatusCode.BadRequest, resCsv.StatusCode);

        // Case B: Renamed .xlsx with non-OpenXML content
        using var reqFakeXlsx = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(fakeBytes, "fake_renamed.xlsx")
        };
        reqFakeXlsx.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var resFakeXlsx = await _client.SendAsync(reqFakeXlsx);
        Assert.Equal(HttpStatusCode.BadRequest, resFakeXlsx.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_03_Upload_Excel_MissingRequiredColumns_ShouldBeRejectedWith400()
    {
        var adminToken = await GetAdminTokenAsync();
        // Missing "Email" and "Role" columns
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName"],
            [
                ["P1_IMP_SV02", "Trần Thị Bình"]
            ]);

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<UserImportPreviewResponseDto>();
        Assert.NotNull(body);
        Assert.False(body.CanConfirm);
        Assert.Contains("Email", body.MissingColumns);
        Assert.Contains("Role", body.MissingColumns);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_04_Upload_Empty_Excel_File_ShouldBeRejectedWith400()
    {
        var adminToken = await GetAdminTokenAsync();
        // Headers present, 0 data rows
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role"],
            Array.Empty<string?[]>());

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<UserImportPreviewResponseDto>();
        Assert.NotNull(body);
        Assert.False(body.CanConfirm);
        Assert.Equal(0, body.TotalRows);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_05_Duplicate_UserCode_ShouldBeDetectedInPreview()
    {
        var adminToken = await GetAdminTokenAsync();
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role"],
            [
                // Existing UserCode in DB (leader.demo)
                ["leader.demo", "Existing Leader", "unique_new1@demo.edu.vn", "Leader"],
                // Duplicate UserCode within the same Excel file
                ["P1_IMP_DUP01", "First User", "unique_new2@demo.edu.vn", "Student"],
                ["P1_IMP_DUP01", "Second User Same Code", "unique_new3@demo.edu.vn", "Student"]
            ]);

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<UserImportPreviewResponseDto>();
        Assert.NotNull(body);
        Assert.False(body.CanConfirm);
        Assert.Equal(2, body.DuplicateUserCodeCount);
        Assert.True(body.ExistingAccountCount >= 1);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_06_Duplicate_Email_ShouldBeDetectedInPreview()
    {
        var adminToken = await GetAdminTokenAsync();
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role"],
            [
                // Existing Email in DB (leader@demo.edu.vn)
                ["P1_IMP_EM01", "User Existing Email", "leader@demo.edu.vn", "Leader"],
                // Duplicate Email within the same file
                ["P1_IMP_EM02", "User A", "dup_in_file@demo.edu.vn", "Student"],
                ["P1_IMP_EM03", "User B", "DUP_IN_FILE@demo.edu.vn", "Lecturer"]
            ]);

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<UserImportPreviewResponseDto>();
        Assert.NotNull(body);
        Assert.False(body.CanConfirm);
        Assert.Equal(2, body.DuplicateEmailCount);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_07_Invalid_Or_Disallowed_AdminRole_ShouldBeDetectedInPreview()
    {
        var adminToken = await GetAdminTokenAsync();
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role"],
            [
                ["P1_IMP_R01", "Phạm Văn D", "pvd_admin_attempt@demo.edu.vn", "Admin"],
                ["P1_IMP_R02", "Lê Văn E", "lve_unknown_role@demo.edu.vn", "SuperManager"]
            ]);

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<UserImportPreviewResponseDto>();
        Assert.NotNull(body);
        Assert.False(body.CanConfirm);
        Assert.Equal(2, body.InvalidRoleCount);
        Assert.All(body.Rows, r => Assert.Contains("Role không hợp lệ", r.Status));
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_08_NonExistent_ClassCode_ShouldBeDetectedInPreview()
    {
        var adminToken = await GetAdminTokenAsync();
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role", "ClassCode"],
            [
                ["P1_IMP_CLS01", "Hoàng Văn F", "hvf_noclass@demo.edu.vn", "Student", "NON_EXISTENT_CLASS_999"]
            ]);

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<UserImportPreviewResponseDto>();
        Assert.NotNull(body);
        Assert.False(body.CanConfirm);
        Assert.Equal(1, body.MissingClassCodeCount);
        Assert.Contains("ClassCode không tồn tại", body.Rows[0].Status);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_09_Duplicate_ParticipantCode_ShouldBeDetectedInPreview()
    {
        var adminToken = await GetAdminTokenAsync();
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role", "ClassCode", "FacultyCode", "ParticipantCode"],
            [
                // Existing ParticipantCode in DB (SUBJ_LEAD_01 belongs to leader.demo)
                ["P1_IMP_PC01", "User 1", "pc01@demo.edu.vn", "Student", "", "FAC_IT", "SUBJ_LEAD_01"],
                // Duplicate ParticipantCode within file
                ["P1_IMP_PC02", "User 2", "pc02@demo.edu.vn", "Student", "", "FAC_IT", "EXP_DUP_99"],
                ["P1_IMP_PC03", "User 3", "pc03@demo.edu.vn", "Lecturer", "", "FAC_IT", "EXP_DUP_99"]
            ]);

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<UserImportPreviewResponseDto>();
        Assert.NotNull(body);
        Assert.False(body.CanConfirm);
        Assert.Equal(2, body.DuplicateParticipantCodeCount);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_10_Valid_Rows_ShouldBePreviewedAndNormalizedAccurately()
    {
        var adminToken = await GetAdminTokenAsync();
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role", "ClassCode", "FacultyCode", "ParticipantCode"],
            [
                ["  P1_IMP_NORM01  ", "  Nguyễn   Văn   Khoa  ", "  NVKHOA@Demo.Edu.Vn  ", "Leader", "", "FAC_IT", ""],
                ["P1_IMP_NORM02", "Trần Thị Lan", "ttlan@demo.edu.vn", "Lecturer", "", "FAC_SE", "EXP_P1_NORM02"]
            ]);

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var body = await res.Content.ReadFromJsonAsync<UserImportPreviewResponseDto>();
        Assert.NotNull(body);
        Assert.True(body.CanConfirm);
        Assert.Equal(2, body.ValidRows);

        // Verify whitespace normalization & email lowercase normalization & null ParticipantCode when empty
        var row1 = body.Rows[0];
        Assert.Equal("P1_IMP_NORM01", row1.UserCode);
        Assert.Equal("Nguyễn Văn Khoa", row1.FullName);
        Assert.Equal("nvkhoa@demo.edu.vn", row1.Email);
        Assert.Equal("LEADERSHIP", row1.NormalizedRole);
        Assert.Null(row1.ParticipantCode); // Not auto-generated from email or name!
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_11_Preview_MustNotCreateAnyAccountsInDatabase()
    {
        var adminToken = await GetAdminTokenAsync();
        int countBefore = await _db.Users.CountAsync();

        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role"],
            [
                ["P1_IMP_NOPERSIST", "Preview Only User", "preview_only@demo.edu.vn", "Lecturer"]
            ]);

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        int countAfter = await _db.Users.CountAsync();
        Assert.Equal(countBefore, countAfter);
        Assert.False(await _db.Users.AnyAsync(u => u.UserName == "P1_IMP_NOPERSIST"));
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_12_Confirm_ShouldCreateIdentityAccounts_AssignRoles_And_RecordHistory()
    {
        var adminToken = await GetAdminTokenAsync();
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role", "ClassCode", "FacultyCode", "ParticipantCode"],
            [
                ["P1_IMP_CONF_LEAD", "Lãnh đạo Import P1", "p1_conf_lead@demo.edu.vn", "Leader", "", "FAC_IT", "EXP_P1_CONF_L1"],
                ["P1_IMP_CONF_LEC", "Giảng viên Import P1", "p1_conf_lec@demo.edu.vn", "Lecturer", "", "FAC_SE", ""],
                ["P1_IMP_CONF_STU", "Sinh viên Import P1", "p1_conf_stu@demo.edu.vn", "Student", TempExistingClassCode, "FAC_IT", "EXP_P1_CONF_S1"]
            ]);

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/confirm")
        {
            Content = BuildMultipartExcelContent(excelBytes, "batch_p1.xlsx")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);

        var confirmBody = await res.Content.ReadFromJsonAsync<UserImportConfirmResponseDto>();
        Assert.NotNull(confirmBody);
        Assert.True(confirmBody.Success);
        Assert.Equal(3, confirmBody.CreatedCount);
        Assert.Equal(0, confirmBody.FailedCount);

        // Verify persisted Identity users, PBKDF2 password hashes, assigned roles, and Student profile
        var stuUser = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserName == "P1_IMP_CONF_STU");
        Assert.NotNull(stuUser);
        Assert.False(string.IsNullOrWhiteSpace(stuUser.PasswordHash));
        Assert.Equal(DatabaseSeeder.StudentRoleId, stuUser.ActiveRoleId);
        Assert.Equal("EXP_P1_CONF_S1", stuUser.AnonymizedSubjectCode);
        Assert.Equal("FAC_IT", stuUser.Department);

        var stuProfile = await _db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == stuUser.Id);
        Assert.NotNull(stuProfile);
        Assert.Equal(_tempClassId, stuProfile.AcademicClassId);

        // Verify Import History API endpoint GET /api/admin/users/import/history/{id}
        using var histReq = new HttpRequestMessage(HttpMethod.Get, $"/api/admin/users/import/history/{confirmBody.ImportId}");
        histReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var histRes = await _client.SendAsync(histReq);
        Assert.Equal(HttpStatusCode.OK, histRes.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_13_Duplicate_Confirm_Submission_ShouldNotCreateDuplicateAccounts()
    {
        var adminToken = await GetAdminTokenAsync();
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role"],
            [
                ["P1_IMP_IDEMP01", "Idempotent User", "p1_idemp01@demo.edu.vn", "Lecturer"]
            ]);

        // First Confirm -> 200 OK
        using var req1 = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/confirm")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req1.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var res1 = await _client.SendAsync(req1);
        Assert.Equal(HttpStatusCode.OK, res1.StatusCode);

        // Second Confirm with exact same file -> Rejected with 422 UnprocessableEntity
        using var req2 = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/confirm")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var res2 = await _client.SendAsync(req2);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, res2.StatusCode);

        int countInDb = await _db.Users.CountAsync(u => u.UserName == "P1_IMP_IDEMP01");
        Assert.Equal(1, countInDb);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_14_Student_Calling_Import_Endpoints_ShouldBeRejectedWith403()
    {
        var studentToken = await LoginAndGetTokenAsync("p1.temp.student.caller", _tempStudentCallerPassword);
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role"],
            [["P1_IMP_S_TRY", "Student Try", "stry@demo.edu.vn", "Student"]]);

        using var reqPreview = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        reqPreview.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var resPreview = await _client.SendAsync(reqPreview);
        Assert.Equal(HttpStatusCode.Forbidden, resPreview.StatusCode);

        using var reqTemplate = new HttpRequestMessage(HttpMethod.Get, "/api/admin/users/import/template");
        reqTemplate.Headers.Authorization = new AuthenticationHeaderValue("Bearer", studentToken);
        var resTemplate = await _client.SendAsync(reqTemplate);
        Assert.Equal(HttpStatusCode.Forbidden, resTemplate.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_15_Lecturer_And_Leader_WithoutAdminRole_ShouldBeRejectedWith403()
    {
        var lecturerToken = await LoginAndGetTokenAsync("lecturer1.demo", "DemoPass_lecturer1.demo_2026!");
        var leaderToken = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");

        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role"],
            [["P1_IMP_L_TRY", "Lecturer Try", "ltry@demo.edu.vn", "Student"]]);

        // Lecturer attempt -> 403 Forbidden
        using var reqLec = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/confirm")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        reqLec.Headers.Authorization = new AuthenticationHeaderValue("Bearer", lecturerToken);
        var resLec = await _client.SendAsync(reqLec);
        Assert.Equal(HttpStatusCode.Forbidden, resLec.StatusCode);

        // Leader attempt -> 403 Forbidden (Admin-only endpoint)
        using var reqLead = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        reqLead.Headers.Authorization = new AuthenticationHeaderValue("Bearer", leaderToken);
        var resLead = await _client.SendAsync(reqLead);
        Assert.Equal(HttpStatusCode.Forbidden, resLead.StatusCode);
    }

    [Fact]
    public async Task P1_16_Unauthenticated_Caller_ShouldBeRejectedWith401()
    {
        var resTemplate = await _client.GetAsync("/api/admin/users/import/template");
        Assert.Equal(HttpStatusCode.Unauthorized, resTemplate.StatusCode);

        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role"],
            [["P1_IMP_ANON", "Anon Try", "anon@demo.edu.vn", "Student"]]);

        var resPreview = await _client.PostAsync("/api/admin/users/import/preview", BuildMultipartExcelContent(excelBytes));
        Assert.Equal(HttpStatusCode.Unauthorized, resPreview.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_17_File_Exceeding_MaxSize_ShouldBeRejectedWith400()
    {
        var adminToken = await GetAdminTokenAsync();
        // 5 MB + 1024 bytes exceeds MaxFileSizeBytes (5 MB)
        var oversizedBytes = new byte[UserExcelImportService.MaxFileSizeBytes + 1024];
        oversizedBytes[0] = 0x50;
        oversizedBytes[1] = 0x4B;
        oversizedBytes[2] = 0x03;
        oversizedBytes[3] = 0x04;

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/preview")
        {
            Content = BuildMultipartExcelContent(oversizedBytes, "oversized.xlsx")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_18_Batch_WithAnyInvalidRow_ShouldRollbackEntireTransactionOnConfirm()
    {
        var adminToken = await GetAdminTokenAsync();
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role"],
            [
                // Row 2 is valid
                ["P1_IMP_TX_VALID01", "Valid Row Before Error", "p1_tx_valid01@demo.edu.vn", "Lecturer"],
                // Row 3 has invalid role ("Admin")
                ["P1_IMP_TX_INVALID02", "Invalid Row", "p1_tx_invalid02@demo.edu.vn", "Admin"]
            ]);

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/confirm")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var res = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);

        // Verify Row 2 was NOT created (All-or-Nothing policy)
        bool row2Created = await _db.Users.AnyAsync(u => u.UserName == "P1_IMP_TX_VALID01");
        Assert.False(row2Created);
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_19_No_Password_Or_Hash_ExposedInAnyResponse()
    {
        var adminToken = await GetAdminTokenAsync();
        var excelBytes = CreateExcelBytes(
            ["UserCode", "FullName", "Email", "Role"],
            [
                ["P1_IMP_SEC_CHK", "Security Check User", "p1_sec_chk@demo.edu.vn", "Student"]
            ]);

        using var reqConfirm = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import/confirm")
        {
            Content = BuildMultipartExcelContent(excelBytes)
        };
        reqConfirm.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var resConfirm = await _client.SendAsync(reqConfirm);
        Assert.Equal(HttpStatusCode.OK, resConfirm.StatusCode);

        var rawJson = await resConfirm.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", rawJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securityStamp", rawJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("AQAAAA", rawJson, StringComparison.Ordinal); // ASP.NET Identity PBKDF2 hash prefix
    }

    [Fact(Skip = "Legacy test sử dụng demo account đã bị vô hiệu theo thiết kế Phase 4.2 (seeder deactivateDemoUsersSql). Coverage tương đương đã có tại suite hiện đại (Phase 4.3B B1-B13, Wave2, P7). Không sửa phạm vi này theo plan B11.")]
    public async Task P1_20_P0_Login_And_Authorization_StillFunctionAfterP1Changes()
    {
        // Verify P0 login & role-protected dashboard access still works
        var leaderToken = await LoginAndGetTokenAsync("leader.demo", "DemoPass_leader.demo_2026!");

        using var reqMe = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        reqMe.Headers.Authorization = new AuthenticationHeaderValue("Bearer", leaderToken);
        var resMe = await _client.SendAsync(reqMe);
        Assert.Equal(HttpStatusCode.OK, resMe.StatusCode);

        using var reqOverview = new HttpRequestMessage(HttpMethod.Get, "/api/dashboard/leadership/overview");
        reqOverview.Headers.Authorization = new AuthenticationHeaderValue("Bearer", leaderToken);
        var resOverview = await _client.SendAsync(reqOverview);
        Assert.Equal(HttpStatusCode.OK, resOverview.StatusCode);
    }
}
