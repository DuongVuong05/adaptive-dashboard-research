using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using AdaptiveDashboard.Backend.Security;
using AdaptiveDashboard.Backend.Seeding;
using AdaptiveDashboard.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "LEADERSHIP,LECTURER,STUDENT,ADMIN")]
public class DashboardController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly AdaptiveDashboardDomainService _domainService;

    private static readonly Dictionary<string, string> StandardWidgetTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["W01"] = "Tổng số sinh viên",
        ["W02"] = "Tỷ lệ hoàn thành học phần",
        ["W03"] = "Xu hướng kết quả học tập",
        ["W04"] = "Thống kê theo khoa/lớp",
        ["W05"] = "Tiến độ bài tập",
        ["W06"] = "Tỷ lệ nộp bài",
        ["W07"] = "Phân bố điểm lớp",
        ["W08"] = "Sinh viên có nguy cơ",
        ["W09"] = "Lịch giảng dạy",
        ["W10"] = "Điểm học tập cá nhân",
        ["W11"] = "Bài tập sắp đến hạn",
        ["W12"] = "Tiến độ học tập cá nhân",
        ["W13"] = "Lịch học",
        ["W14"] = "Thông báo",
        ["W15"] = "Công việc ưu tiên"
    };

    private static string CleanWidgetTitle(string? code, string? currentTitle)
    {
        if (!string.IsNullOrEmpty(code) && StandardWidgetTitles.TryGetValue(code, out var stdTitle))
        {
            return stdTitle;
        }
        return currentTitle ?? string.Empty;
    }

    public DashboardController(ApplicationDbContext db, AdaptiveDashboardDomainService domainService)
    {
        _db = db;
        _domainService = domainService;
    }

    /// <summary>
    /// GET /api/dashboard/widgets/catalog
    /// Trả về toàn bộ danh mục 15 Widget W01–W15 kèm danh sách vai trò được phép (SupportedRoles).
    /// </summary>
    [HttpGet("widgets/catalog")]
    public async Task<IActionResult> GetWidgetCatalog(CancellationToken ct)
    {
        var (_, roleId, _) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var allPermissions = await (from p in _db.WidgetRolePermissions.AsNoTracking()
                                    join r in _db.Roles.AsNoTracking() on p.RoleId equals r.Id
                                    where p.IsAllowed
                                    select new
                                    {
                                        p.WidgetId,
                                        p.RoleId,
                                        RoleCode = r.Code,
                                        p.IsMandatoryForRole,
                                        p.IsDefaultForRole,
                                        p.RolePriorityOrder
                                    }).ToListAsync(ct);

        var widgets = await _db.Widgets
            .AsNoTracking()
            .Where(w => w.Status == WidgetStatuses.Active)
            .OrderBy(w => w.Code)
            .ToListAsync(ct);

        var result = widgets.Select(w =>
        {
            var wPerms = allPermissions.Where(p => p.WidgetId == w.Id).ToList();
            var rolePerm = wPerms.FirstOrDefault(p => p.RoleId == roleId);
            return new
            {
                id = w.Id.ToString(),
                widgetId = w.Id.ToString(),
                code = w.Code,
                widgetCode = w.Code,
                title = CleanWidgetTitle(w.Code, w.Name),
                widgetName = CleanWidgetTitle(w.Code, w.Name),
                description = w.Description,
                category = w.Category.ToUpperInvariant(),
                defaultWidth = w.DefaultWidth,
                defaultHeight = w.DefaultHeight,
                minWidth = 3,
                minHeight = 2,
                componentName = w.Code,
                isActive = w.Status == WidgetStatuses.Active,
                supportedRoles = wPerms.Select(p => p.RoleCode).Distinct().OrderBy(c => c).ToList(),
                isMandatoryForRole = rolePerm?.IsMandatoryForRole ?? wPerms.Any(p => p.IsMandatoryForRole),
                isDefaultForRole = rolePerm?.IsDefaultForRole ?? true,
                rolePriorityOrder = rolePerm?.RolePriorityOrder ?? w.DefaultPriority
            };
        }).ToList();

        return Ok(result);
    }

    [HttpGet("widgets")]
    public async Task<IActionResult> GetWidgets(CancellationToken ct)
    {
        var (_, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (roleCode == RoleCodes.Admin)
        {
            return await GetWidgetCatalog(ct);
        }

        var allRoleCodesByWidget = await (from p in _db.WidgetRolePermissions.AsNoTracking()
                                          join r in _db.Roles.AsNoTracking() on p.RoleId equals r.Id
                                          where p.IsAllowed
                                          select new { p.WidgetId, r.Code })
                                         .ToListAsync(ct);

        var roleMap = allRoleCodesByWidget
            .GroupBy(x => x.WidgetId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Code).Distinct().OrderBy(c => c).ToList());

        var rows = await (from p in _db.WidgetRolePermissions.AsNoTracking()
                          join w in _db.Widgets.AsNoTracking() on p.WidgetId equals w.Id
                          where p.RoleId == roleId && p.IsAllowed && w.Status == WidgetStatuses.Active
                          orderby p.RolePriorityOrder, w.Code
                          select new { Widget = w, Permission = p })
                         .ToListAsync(ct);

        var widgets = rows.Select(x => new
        {
            id = x.Widget.Id.ToString(),
            widgetId = x.Widget.Id.ToString(),
            code = x.Widget.Code,
            widgetCode = x.Widget.Code,
            title = CleanWidgetTitle(x.Widget.Code, x.Widget.Name),
            widgetName = CleanWidgetTitle(x.Widget.Code, x.Widget.Name),
            description = x.Widget.Description,
            category = x.Widget.Category.ToUpperInvariant(),
            defaultWidth = x.Widget.DefaultWidth,
            defaultHeight = x.Widget.DefaultHeight,
            minWidth = 3,
            minHeight = 2,
            componentName = x.Widget.Code,
            isActive = x.Widget.Status == WidgetStatuses.Active,
            supportedRoles = roleMap.TryGetValue(x.Widget.Id, out var roles) ? roles : new List<string> { roleCode },
            isMandatoryForRole = x.Permission.IsMandatoryForRole,
            isDefaultForRole = x.Permission.IsDefaultForRole,
            rolePriorityOrder = x.Permission.RolePriorityOrder
        }).ToList();

        return Ok(widgets);
    }

    private static List<DashboardLayoutItem> BuildBaselineItemsForRole(
        IEnumerable<(Widget Widget, WidgetRolePermission Permission)> roleWidgets,
        bool pinMandatory)
    {
        var items = new List<DashboardLayoutItem>();
        int currentX = 0;
        int currentY = 0;
        int rowMaxHeight = 0;
        int order = 1;

        foreach (var (w, p) in roleWidgets)
        {
            int width = Math.Clamp(w.DefaultWidth, 3, 12);
            int height = Math.Clamp(w.DefaultHeight, 2, 12);

            if (currentX + width > 12)
            {
                currentX = 0;
                currentY += Math.Max(3, rowMaxHeight);
                rowMaxHeight = 0;
            }

            items.Add(new DashboardLayoutItem
            {
                Id = Guid.NewGuid(),
                WidgetId = w.Id,
                Widget = w,
                PositionX = currentX,
                PositionY = currentY,
                Width = width,
                Height = height,
                DisplayOrder = order++,
                IsVisible = true,
                IsPinned = pinMandatory && p.IsMandatoryForRole
            });

            currentX += width;
            if (height > rowMaxHeight)
            {
                rowMaxHeight = height;
            }
        }

        return items;
    }

    private static bool TryValidateDashboardMode(
        string? rawMode,
        bool allowDefaultWhenOmitted,
        bool isQueryKeyPresent,
        out string normalizedMode)
    {
        if (isQueryKeyPresent && string.IsNullOrWhiteSpace(rawMode))
        {
            normalizedMode = string.Empty;
            return false;
        }

        if (string.IsNullOrWhiteSpace(rawMode))
        {
            if (allowDefaultWhenOmitted)
            {
                normalizedMode = DashboardModes.D1RoleBased;
                return true;
            }

            normalizedMode = string.Empty;
            return false;
        }

        switch (rawMode.Trim().ToUpperInvariant())
        {
            case "D0":
                normalizedMode = DashboardModes.D0Fixed;
                return true;
            case "D1":
                normalizedMode = DashboardModes.D1RoleBased;
                return true;
            case "D2":
                normalizedMode = DashboardModes.D2RoleAndBehavior;
                return true;
            default:
                normalizedMode = string.Empty;
                return false;
        }
    }

    /// <summary>
    /// Orders widgets cleanly by Dashboard Mode:
    /// - D0 (Fixed Dashboard): fixed catalog Widget.Code ASC order (does NOT apply D1 role-priority optimization).
    /// - D1 / D2: role-prioritized order (RolePriorityOrder ASC, then Widget.Code ASC).
    /// </summary>
    public static List<(Widget Widget, WidgetRolePermission Permission)> OrderWidgetsForMode(
        IEnumerable<(Widget Widget, WidgetRolePermission Permission)> roleWidgets,
        string normalizedMode)
    {
        if (string.Equals(normalizedMode, DashboardModes.D0Fixed, StringComparison.OrdinalIgnoreCase))
        {
            return roleWidgets
                .OrderBy(x => x.Widget.Code, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        return roleWidgets
            .OrderBy(x => x.Permission.RolePriorityOrder)
            .ThenBy(x => x.Widget.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    [HttpGet("layout")]
    public async Task<IActionResult> GetLayout([FromQuery] string? mode = null, CancellationToken ct = default)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        bool hasModeQueryKey = HttpContext?.Request?.Query?.ContainsKey("mode") == true;
        if (!TryValidateDashboardMode(mode, allowDefaultWhenOmitted: true, isQueryKeyPresent: hasModeQueryKey, out var normMode))
        {
            return BadRequest(new
            {
                message = "Tham số mode không hợp lệ. Chỉ chấp nhận các giá trị: D0, D1, D2."
            });
        }

        var effectiveRoleId = roleCode == RoleCodes.Admin
            ? DatabaseSeeder.LeadershipRoleId
            : roleId;

        // Phase 1.6 Backend Experiment Lock: prevent non-coordinator participants from bypassing
        // their active server-controlled ExperimentSession.CurrentCondition via direct API calls.
        var lockedCondition = await ResolveActiveLockedExperimentConditionAsync(userId, roleCode, ct);
        if (!string.IsNullOrWhiteSpace(lockedCondition))
        {
            var allowedLayoutMode = MapConditionToLayoutMode(lockedCondition);
            if (!string.Equals(normMode, allowedLayoutMode, StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = $"Phiên thực nghiệm đang khóa ở điều kiện {lockedCondition} ({allowedLayoutMode}). Không được phép truy cập bố cục {normMode}.",
                    lockedCondition,
                    allowedMode = allowedLayoutMode
                });
            }
        }

        var roleWidgetsRaw = await (from p in _db.WidgetRolePermissions.AsNoTracking()
                                    join w in _db.Widgets.AsNoTracking() on p.WidgetId equals w.Id
                                    where p.RoleId == effectiveRoleId && p.IsAllowed && w.Status == WidgetStatuses.Active
                                    orderby p.RolePriorityOrder, w.Code
                                    select new { Widget = w, Permission = p })
                                   .ToListAsync(ct);

        var roleWidgets = OrderWidgetsForMode(roleWidgetsRaw.Select(x => (x.Widget, x.Permission)), normMode);
        var mandatoryMap = roleWidgets.ToDictionary(x => x.Widget.Id, x => x.Permission.IsMandatoryForRole);
        var widgetMetaMap = roleWidgets.ToDictionary(x => x.Widget.Id, x => x.Widget);

        // D0 – Fixed Dashboard: always return immutable catalog baseline layout (never overwritten by user edits)
        if (normMode == DashboardModes.D0Fixed)
        {
            var baselineItems = BuildBaselineItemsForRole(roleWidgets, pinMandatory: false);
            return Ok(new
            {
                layoutId = $"baseline-d0-{roleCode.ToLowerInvariant()}",
                role = roleCode,
                mode = DashboardModes.D0Fixed,
                version = 1,
                isLocked = true,
                isDraggable = false,
                isResizable = false,
                canUndo = false,
                items = baselineItems.Select(i => new
                {
                    widgetId = i.WidgetId.ToString(),
                    widgetCode = i.Widget?.Code ?? "W_UNKNOWN",
                    title = CleanWidgetTitle(i.Widget?.Code, i.Widget?.Name),
                    description = i.Widget?.Description ?? string.Empty,
                    category = (i.Widget?.Category ?? "ACADEMIC").ToUpperInvariant(),
                    posX = i.PositionX,
                    posY = i.PositionY,
                    width = i.Width,
                    height = i.Height,
                    minWidth = 3,
                    minHeight = 2,
                    isPinned = false,
                    isVisible = true,
                    displayOrder = i.DisplayOrder,
                    isMandatory = mandatoryMap.TryGetValue(i.WidgetId, out var isMand) && isMand
                }).ToList()
            });
        }

        // D1 – Role-based Dashboard (DEC-01): immutable role-prioritized baseline layout (personalization & manual editing locked)
        if (normMode == DashboardModes.D1RoleBased)
        {
            var roleBaselineItems = BuildBaselineItemsForRole(roleWidgets, pinMandatory: false);
            return Ok(new
            {
                layoutId = $"baseline-d1-{roleCode.ToLowerInvariant()}",
                role = roleCode,
                mode = DashboardModes.D1RoleBased,
                version = 1,
                isLocked = true,
                isDraggable = false,
                isResizable = false,
                canUndo = false,
                items = roleBaselineItems.Select(i => new
                {
                    widgetId = i.WidgetId.ToString(),
                    widgetCode = i.Widget?.Code ?? "W_UNKNOWN",
                    title = CleanWidgetTitle(i.Widget?.Code, i.Widget?.Name),
                    description = i.Widget?.Description ?? string.Empty,
                    category = (i.Widget?.Category ?? "ACADEMIC").ToUpperInvariant(),
                    posX = i.PositionX,
                    posY = i.PositionY,
                    width = i.Width,
                    height = i.Height,
                    minWidth = 3,
                    minHeight = 2,
                    isPinned = false,
                    isVisible = true,
                    displayOrder = i.DisplayOrder,
                    isMandatory = mandatoryMap.TryGetValue(i.WidgetId, out var isMand) && isMand
                }).ToList()
            });
        }

        var layout = await _db.DashboardLayouts
            .Include(l => l.Items)
            .ThenInclude(i => i.Widget)
            .Where(l => l.UserId == userId && l.RoleId == effectiveRoleId && l.DashboardMode == normMode && l.IsActive)
            .OrderByDescending(l => l.VersionNumber)
            .FirstOrDefaultAsync(ct);

        if (layout == null)
        {
            // Phase 4.3B (Batch B8, ESC-08): D2 baseline does NOT pin mandatory widgets —
            // consistent with D0/D1 baselines. Only affects newly created baselines;
            // previously saved layouts are untouched.
            var initialItems = BuildBaselineItemsForRole(roleWidgets, pinMandatory: false);
            foreach (var item in initialItems)
            {
                item.Widget = null!; // Avoid EF Core re-inserting existing Widgets
            }

            var prevMaxVersion = await _db.DashboardLayouts
                .Where(l => l.UserId == userId && l.RoleId == effectiveRoleId && l.DashboardMode == normMode)
                .Select(l => (int?)l.VersionNumber)
                .MaxAsync(ct) ?? 0;

            layout = new DashboardLayout
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                RoleId = effectiveRoleId,
                DashboardMode = normMode,
                VersionNumber = prevMaxVersion + 1,
                LayoutName = $"{normMode} Default Role Layout",
                IsActive = true,
                TriggerSource = LayoutTriggerSources.RoleTemplate,
                GridColumns = 12,
                CreatedAt = DateTimeOffset.UtcNow,
                Items = initialItems
            };

            _db.DashboardLayouts.Add(layout);
            await _db.SaveChangesAsync(ct);
        }

        var orderedItems = layout.Items
            .OrderBy(i => i.PositionY)
            .ThenBy(i => i.PositionX)
            .ThenBy(i => i.DisplayOrder)
            .Select(i =>
            {
                widgetMetaMap.TryGetValue(i.WidgetId, out var meta);
                var w = i.Widget ?? meta;
                var isMand = mandatoryMap.TryGetValue(i.WidgetId, out var m) && m;
                return new
                {
                    widgetId = i.WidgetId.ToString(),
                    widgetCode = w?.Code ?? "W_UNKNOWN",
                    title = CleanWidgetTitle(w?.Code, w?.Name),
                    description = w?.Description ?? string.Empty,
                    category = (w?.Category ?? "ACADEMIC").ToUpperInvariant(),
                    posX = i.PositionX,
                    posY = i.PositionY,
                    width = i.Width,
                    height = i.Height,
                    minWidth = 3,
                    minHeight = 2,
                    isPinned = i.IsPinned,
                    isVisible = isMand || i.IsVisible,
                    displayOrder = i.DisplayOrder,
                    isMandatory = isMand
                };
            }).ToList();

        return Ok(new
        {
            layoutId = layout.Id.ToString(),
            role = roleCode,
            mode = layout.DashboardMode,
            version = layout.VersionNumber,
            isLocked = false,
            isDraggable = true,
            isResizable = true,
            canUndo = layout.ParentLayoutId.HasValue,
            items = orderedItems
        });
    }

    public record SaveLayoutRequest(
        string? Role,
        string Mode,
        List<SaveLayoutItemRequest> Items);

    public record SaveLayoutItemRequest(
        string WidgetId,
        int PosX,
        int PosY,
        int Width,
        int Height,
        bool IsPinned,
        bool IsVisible,
        int DisplayOrder,
        string? WidgetCode = null);

    [HttpPut("layout")]
    public async Task<IActionResult> SaveLayout([FromBody] SaveLayoutRequest request, CancellationToken ct)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (!string.IsNullOrWhiteSpace(request.Role) && roleCode != RoleCodes.Admin)
        {
            var clientRequestedRole = AuthClaimsExtensions.NormalizeRoleCode(request.Role);
            if (!string.Equals(clientRequestedRole, roleCode, StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Không được phép lưu bố cục cho vai trò khác với quyền hạn đã xác thực."
                });
            }
        }

        if (!TryValidateDashboardMode(request?.Mode, allowDefaultWhenOmitted: false, isQueryKeyPresent: true, out var normMode))
        {
            return BadRequest(new
            {
                message = "Tham số mode không hợp lệ hoặc bị bỏ trống. Chỉ chấp nhận D2 khi lưu bố cục."
            });
        }

        if (normMode == DashboardModes.D0Fixed)
        {
            return BadRequest(new { message = "Chế độ D0 (Dashboard cố định) không cho phép thay đổi bố cục." });
        }

        if (normMode == DashboardModes.D1RoleBased)
        {
            return BadRequest(new { message = "Chế độ D1 (Dashboard theo vai trò) đã khóa chỉnh sửa và cá nhân hóa. Chỉ chế độ D2 cho phép lưu bố cục." });
        }

        // Phase 1.6 Backend Experiment Lock: block D2 layout mutation while session is locked at D0 or D1
        var saveLockedCondition = await ResolveActiveLockedExperimentConditionAsync(userId, roleCode, ct);
        if (!string.IsNullOrWhiteSpace(saveLockedCondition))
        {
            var allowedSaveMode = MapConditionToLayoutMode(saveLockedCondition);
            if (!string.Equals(normMode, allowedSaveMode, StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = $"Phiên thực nghiệm đang khóa ở điều kiện {saveLockedCondition}. Không được phép lưu bố cục {normMode}.",
                    lockedCondition = saveLockedCondition,
                    allowedMode = allowedSaveMode
                });
            }
        }

        var effectiveRoleId = roleCode == RoleCodes.Admin
            ? DatabaseSeeder.LeadershipRoleId
            : roleId;

        var permittedWidgets = await (from p in _db.WidgetRolePermissions.AsNoTracking()
                                      join w in _db.Widgets.AsNoTracking() on p.WidgetId equals w.Id
                                      where p.RoleId == effectiveRoleId && p.IsAllowed && w.Status == WidgetStatuses.Active
                                      select new { Widget = w, Permission = p })
                                     .ToListAsync(ct);

        var allowedById = permittedWidgets.ToDictionary(x => x.Widget.Id, x => x);
        var allowedByCode = permittedWidgets.ToDictionary(x => x.Widget.Code, x => x, StringComparer.OrdinalIgnoreCase);

        var allWidgetsByCode = await _db.Widgets
            .AsNoTracking()
            .ToDictionaryAsync(w => w.Code, w => w.Id, StringComparer.OrdinalIgnoreCase, ct);

        var newItems = new List<DashboardLayoutItem>();
        var seenWidgetIds = new HashSet<Guid>();
        int idx = 1;

        foreach (var item in request.Items ?? Enumerable.Empty<SaveLayoutItemRequest>())
        {
            Guid resolvedWidgetId = Guid.Empty;
            if (Guid.TryParse(item.WidgetId, out var parsedGuid))
            {
                resolvedWidgetId = parsedGuid;
            }
            else if (!string.IsNullOrWhiteSpace(item.WidgetCode) && allWidgetsByCode.TryGetValue(item.WidgetCode.Trim(), out var codeGuid))
            {
                resolvedWidgetId = codeGuid;
            }
            else if (!string.IsNullOrWhiteSpace(item.WidgetId) && allWidgetsByCode.TryGetValue(item.WidgetId.Trim(), out var idAsCodeGuid))
            {
                resolvedWidgetId = idAsCodeGuid;
            }

            if (resolvedWidgetId == Guid.Empty || !allowedById.TryGetValue(resolvedWidgetId, out var permEntry))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = $"Widget '{item.WidgetCode ?? item.WidgetId}' không thuộc phạm vi quyền hạn của vai trò {roleCode}."
                });
            }

            if (!seenWidgetIds.Add(resolvedWidgetId))
            {
                continue;
            }

            bool isMandatory = permEntry.Permission.IsMandatoryForRole;
            if (isMandatory && !item.IsVisible)
            {
                return BadRequest(new
                {
                    message = $"Widget '{permEntry.Widget.Code}' là widget bắt buộc đối với vai trò {roleCode}, không được phép ẩn hoặc xóa."
                });
            }

            newItems.Add(new DashboardLayoutItem
            {
                Id = Guid.NewGuid(),
                WidgetId = resolvedWidgetId,
                PositionX = Math.Clamp(item.PosX, 0, 11),
                PositionY = Math.Max(0, item.PosY),
                Width = Math.Clamp(item.Width, 3, 12),
                Height = Math.Clamp(item.Height, 2, 12),
                DisplayOrder = Math.Max(1, item.DisplayOrder > 0 ? item.DisplayOrder : idx),
                IsVisible = isMandatory || item.IsVisible,
                IsPinned = item.IsPinned
            });
            idx++;
        }

        // BUG-P6-04 Fix: Verify all mandatory widgets for this role are present in the layout
        var mandatoryPermitted = permittedWidgets.Where(x => x.Permission.IsMandatoryForRole).ToList();
        foreach (var mand in mandatoryPermitted)
        {
            if (!seenWidgetIds.Contains(mand.Widget.Id))
            {
                return BadRequest(new
                {
                    message = $"Bố cục thiếu widget bắt buộc '{mand.Widget.Code}' ({mand.Widget.Name}) của vai trò {roleCode}."
                });
            }
        }

        var activeLayouts = await _db.DashboardLayouts
            .Where(l => l.UserId == userId && l.RoleId == effectiveRoleId && l.DashboardMode == normMode && l.IsActive)
            .OrderByDescending(l => l.VersionNumber)
            .ToListAsync(ct);

        var activeLayout = activeLayouts.FirstOrDefault();

        var maxVersion = await _db.DashboardLayouts
            .Where(l => l.UserId == userId && l.RoleId == effectiveRoleId && l.DashboardMode == normMode)
            .Select(l => (int?)l.VersionNumber)
            .MaxAsync(ct) ?? 0;

        int nextVersion = maxVersion + 1;

        if (activeLayouts.Count > 0)
        {
            foreach (var old in activeLayouts)
            {
                old.IsActive = false;
            }
            await _db.SaveChangesAsync(ct);
        }

        var newLayout = new DashboardLayout
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = effectiveRoleId,
            DashboardMode = normMode,
            VersionNumber = nextVersion,
            LayoutName = $"{normMode} Custom Layout v{nextVersion}",
            IsActive = true,
            TriggerSource = LayoutTriggerSources.UserManual,
            ParentLayoutId = activeLayout?.Id,
            GridColumns = 12,
            CreatedAt = DateTimeOffset.UtcNow,
            Items = newItems
        };

        _db.DashboardLayouts.Add(newLayout);
        await _db.SaveChangesAsync(ct);

        return Ok(new
        {
            success = true,
            layoutId = newLayout.Id.ToString(),
            mode = normMode,
            version = nextVersion,
            canUndo = newLayout.ParentLayoutId.HasValue,
            savedAt = DateTimeOffset.UtcNow.ToString("o"),
            message = "Đã lưu bố cục thành công."
        });
    }

    [HttpPost("layout/undo")]
    public async Task<IActionResult> UndoLayout([FromQuery] string? mode = null, CancellationToken ct = default)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;

        var query = _db.DashboardLayouts
            .Include(l => l.Items)
            .Where(l => l.UserId == userId && l.RoleId == effectiveRoleId && l.IsActive);

        bool hasModeQueryKey = HttpContext?.Request?.Query?.ContainsKey("mode") == true;
        if (hasModeQueryKey || !string.IsNullOrWhiteSpace(mode))
        {
            if (!TryValidateDashboardMode(mode, allowDefaultWhenOmitted: false, isQueryKeyPresent: hasModeQueryKey, out var normMode))
            {
                return BadRequest(new
                {
                    message = "Tham số mode không hợp lệ. Chỉ chấp nhận các giá trị: D0, D1, D2."
                });
            }

            if (normMode == DashboardModes.D0Fixed || normMode == DashboardModes.D1RoleBased)
            {
                return BadRequest(new
                {
                    message = "Chế độ D0 và D1 đã khóa bố cục, không hỗ trợ hoàn tác (Undo). Chỉ chế độ D2 hỗ trợ hoàn tác."
                });
            }

            query = query.Where(l => l.DashboardMode == normMode);
        }
        else
        {
            query = query.Where(l => l.DashboardMode == DashboardModes.D2RoleAndBehavior);
        }

        var currentLayout = await query
            .OrderByDescending(l => l.VersionNumber)
            .FirstOrDefaultAsync(ct);

        if (currentLayout?.ParentLayoutId == null)
        {
            return BadRequest(new { message = "Không có phiên bản trước đó để hoàn tác." });
        }

        var parentLayout = await _db.DashboardLayouts
            .Include(l => l.Items)
            .ThenInclude(i => i.Widget)
            .FirstOrDefaultAsync(l => l.Id == currentLayout.ParentLayoutId && l.UserId == userId, ct);

        if (parentLayout == null)
        {
            return NotFound(new { message = "Không tìm thấy phiên bản cha thuộc sở hữu của người dùng." });
        }

        currentLayout.IsActive = false;
        await _db.SaveChangesAsync(ct);

        parentLayout.IsActive = true;
        await _db.SaveChangesAsync(ct);

        // Phase 4.3 Pre-Pilot Patch (GAP-P1-03 & GAP-P0-04):
        // When undoing an AI_ADAPTATION layout via the UI Layout Undo button, synchronize the
        // originating Recommendation + RecommendationFeedback (and reverse ExplicitScore ONLY
        // when !isProfileFrozen), keeping AI_ADAPTATION undo strictly separated from USER_MANUAL undo.
        Guid? activeSessionId = null;
        string? activeCondition = null;
        bool isProfileFrozen = false;
        string? undoneRecommendationId = null;
        string? previousDecisionAction = null;

        var participantCode = await _db.ExperimentSubjectMappings
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .Select(m => m.ParticipantCode)
            .FirstOrDefaultAsync(ct);

        if (!string.IsNullOrWhiteSpace(participantCode))
        {
            var activeSess = await _db.ExperimentSessions
                .AsNoTracking()
                .Where(s => s.ParticipantCode == participantCode && s.Status == ExperimentSessionStatuses.InProgress)
                .OrderByDescending(s => s.StartedAt)
                .Select(s => new { s.Id, s.CurrentCondition, s.IsProfileFrozen })
                .FirstOrDefaultAsync(ct);

            if (activeSess != null)
            {
                activeSessionId = activeSess.Id;
                activeCondition = activeSess.CurrentCondition;
                isProfileFrozen = activeSess.IsProfileFrozen;
            }
        }

        if (string.Equals(currentLayout.TriggerSource, LayoutTriggerSources.AiAdaptation, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(currentLayout.Metadata))
        {
            Guid? sourceRecId = null;
            try
            {
                using var metaDoc = System.Text.Json.JsonDocument.Parse(currentLayout.Metadata);
                if (metaDoc.RootElement.TryGetProperty("sourceRecommendationId", out var prop) &&
                    prop.ValueKind == System.Text.Json.JsonValueKind.String &&
                    Guid.TryParse(prop.GetString(), out var parsedRecId))
                {
                    sourceRecId = parsedRecId;
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // Ignore malformed layout metadata
            }

            if (sourceRecId.HasValue)
            {
                var rec = await _db.Recommendations
                    .Include(r => r.Feedback)
                    .FirstOrDefaultAsync(r => r.Id == sourceRecId.Value && r.UserId == userId, ct);

                if (rec != null && string.Equals(rec.Status, RecommendationStatuses.Accepted, StringComparison.OrdinalIgnoreCase))
                {
                    var nowUtc = DateTimeOffset.UtcNow;
                    undoneRecommendationId = rec.Id.ToString();
                    previousDecisionAction = RecommendationFeedbackActions.Accepted;

                    rec.Status = RecommendationStatuses.Pending;
                    rec.RespondedAt = null;

                    if (!isProfileFrozen)
                    {
                        var pref = await _db.UserPreferences.FirstOrDefaultAsync(
                            p => p.UserId == userId && p.RoleId == effectiveRoleId && p.WidgetId == rec.WidgetId,
                            ct);
                        if (pref != null)
                        {
                            pref.ExplicitScore = Math.Clamp((pref.ExplicitScore ?? 0.0) - 1.5, -3.0, 3.0);
                            pref.PreferenceScore = InteractionsController.ComputeCombinedPreferenceScore(pref.ImplicitScore, pref.ExplicitScore);
                            pref.UpdatedAt = nowUtc;
                        }
                    }

                    string undoCommentJson = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        previousAction = previousDecisionAction,
                        undoneVia = "LAYOUT_UNDO",
                        undoneAtUtc = nowUtc.ToString("o")
                    });

                    if (rec.Feedback == null)
                    {
                        _db.RecommendationFeedbacks.Add(new RecommendationFeedback
                        {
                            Id = Guid.NewGuid(),
                            RecommendationId = rec.Id,
                            UserId = userId,
                            SessionId = activeSessionId ?? rec.ExperimentSessionId,
                            DashboardCondition = activeCondition ?? rec.DashboardCondition,
                            FeedbackAction = RecommendationFeedbackActions.Undo,
                            Comment = undoCommentJson,
                            CreatedAt = nowUtc
                        });
                    }
                    else
                    {
                        rec.Feedback.SessionId ??= activeSessionId ?? rec.ExperimentSessionId;
                        rec.Feedback.DashboardCondition ??= activeCondition ?? rec.DashboardCondition;
                        rec.Feedback.FeedbackAction = RecommendationFeedbackActions.Undo;
                        if (string.IsNullOrWhiteSpace(rec.Feedback.Comment))
                        {
                            rec.Feedback.Comment = undoCommentJson;
                        }
                    }

                    await _db.SaveChangesAsync(ct);
                }
            }
        }

        var mandatoryLookup = await _db.WidgetRolePermissions
            .AsNoTracking()
            .Where(p => p.RoleId == effectiveRoleId && p.IsAllowed)
            .ToDictionaryAsync(p => p.WidgetId, p => p.IsMandatoryForRole, ct);

        return Ok(new
        {
            success = true,
            layoutId = parentLayout.Id.ToString(),
            role = roleCode,
            mode = parentLayout.DashboardMode,
            version = parentLayout.VersionNumber,
            canUndo = parentLayout.ParentLayoutId.HasValue,
            undoneTriggerSource = currentLayout.TriggerSource,
            undoneRecommendationId,
            previousDecisionAction,
            profileFrozen = isProfileFrozen,
            items = parentLayout.Items
                .OrderBy(i => i.PositionY)
                .ThenBy(i => i.PositionX)
                .ThenBy(i => i.DisplayOrder)
                .Select(i =>
                {
                    bool isMand = mandatoryLookup.TryGetValue(i.WidgetId, out var m) && m;
                    return new
                    {
                        widgetId = i.WidgetId.ToString(),
                        widgetCode = i.Widget?.Code ?? "W_UNKNOWN",
                        title = CleanWidgetTitle(i.Widget?.Code, i.Widget?.Name),
                        description = i.Widget?.Description ?? string.Empty,
                        category = (i.Widget?.Category ?? "ACADEMIC").ToUpperInvariant(),
                        posX = i.PositionX,
                        posY = i.PositionY,
                        width = i.Width,
                        height = i.Height,
                        minWidth = 3,
                        minHeight = 2,
                        isPinned = i.IsPinned,
                        isVisible = isMand || i.IsVisible,
                        displayOrder = i.DisplayOrder,
                        isMandatory = isMand
                    };
                }).ToList()
        });
    }

    [HttpPost("reset")]
    public async Task<IActionResult> ResetLayout([FromQuery] string? mode = null, CancellationToken ct = default)
    {
        var (userId, roleId, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);
        var effectiveRoleId = roleCode == RoleCodes.Admin ? DatabaseSeeder.LeadershipRoleId : roleId;

        bool hasModeQueryKey = HttpContext?.Request?.Query?.ContainsKey("mode") == true;
        if (!TryValidateDashboardMode(mode, allowDefaultWhenOmitted: true, isQueryKeyPresent: hasModeQueryKey, out var normMode))
        {
            return BadRequest(new
            {
                message = "Tham số mode không hợp lệ. Chỉ chấp nhận các giá trị: D0, D1, D2."
            });
        }

        if (normMode == DashboardModes.D0Fixed || normMode == DashboardModes.D1RoleBased)
        {
            return await GetLayout(normMode, ct);
        }

        var layouts = await _db.DashboardLayouts
            .Where(l => l.UserId == userId && l.RoleId == effectiveRoleId && l.DashboardMode == normMode && l.IsActive)
            .ToListAsync(ct);

        foreach (var l in layouts)
        {
            l.IsActive = false;
        }

        await _db.SaveChangesAsync(ct);

        return await GetLayout(normMode, ct);
    }

    /// <summary>
    /// Endpoint thống kê điều hành cấp Lãnh đạo (Leader-only RBAC guard).
    /// </summary>
    [Authorize(Roles = "LEADERSHIP,ADMIN")]
    [HttpGet("leadership/overview")]
    public async Task<IActionResult> GetLeadershipOverview(CancellationToken ct)
    {
        var totalStudents = await _db.Students.CountAsync(ct);
        var totalCourses = await _db.Courses.CountAsync(ct);
        var totalClasses = await _db.AcademicClasses.CountAsync(ct);

        return Ok(new
        {
            scope = "UNIVERSITY_LEADERSHIP",
            totalStudents,
            totalCourses,
            totalClasses,
            generatedAt = DateTimeOffset.UtcNow.ToString("o")
        });
    }

    /// <summary>
    /// Endpoint lấy thông tin học phần phụ trách của Giảng viên (Lecturer scope guard).
    /// Giảng viên không thể truy cập học phần do giảng viên khác phụ trách.
    /// </summary>
    [Authorize(Roles = "LECTURER,ADMIN")]
    [HttpGet("lecturer/courses/{courseId:guid}")]
    public async Task<IActionResult> GetLecturerCourse([FromRoute] Guid courseId, CancellationToken ct)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        var course = await _db.Courses
            .AsNoTracking()
            .Include(c => c.Enrollments)
            .Include(c => c.Assignments)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct);

        if (course == null)
        {
            return NotFound(new { message = "Không tìm thấy học phần." });
        }

        if (roleCode == RoleCodes.Lecturer && course.LecturerUserId != userId)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Giảng viên chỉ được phép truy cập dữ liệu học phần do chính mình phụ trách."
            });
        }

        return Ok(new
        {
            courseId = course.Id,
            courseCode = course.CourseCode,
            courseName = course.CourseName,
            semester = course.Semester,
            enrollmentCount = course.Enrollments.Count,
            assignmentCount = course.Assignments.Count
        });
    }

    private async Task<bool> IsLecturerAssignedToClassAsync(Guid lecturerUserId, string classCode, CancellationToken ct)
    {
        var normClass = classCode.Trim();
        return await _db.AcademicClasses
            .AsNoTracking()
            .AnyAsync(c => c.ClassCode == normClass &&
                           (c.AdvisorUserId == lecturerUserId ||
                            c.Schedules.Any(sch => sch.LecturerUserId == lecturerUserId) ||
                            c.Students.Any(st => st.Enrollments.Any(e => e.Course.LecturerUserId == lecturerUserId))),
                ct);
    }

    /// <summary>
    /// GET /api/dashboard/overview
    /// Tổng hợp dữ liệu thực tế cho các widget W01–W15 theo đúng vai trò (Leader, Lecturer, Student).
    /// </summary>
    [HttpGet("overview")]
    public async Task<IActionResult> GetDashboardOverview(
        [FromQuery] string? classCode = null,
        [FromQuery] string? courseCode = null,
        [FromQuery] string? semester = null,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (roleCode == RoleCodes.Student)
        {
            var ownStudent = await _db.Students
                .AsNoTracking()
                .Include(s => s.AcademicClass)
                .Include(s => s.Enrollments)
                    .ThenInclude(e => e.Course)
                .FirstOrDefaultAsync(s => s.UserId == userId, ct);

            if (!string.IsNullOrWhiteSpace(classCode) &&
                (ownStudent?.AcademicClass == null ||
                 !string.Equals(ownStudent.AcademicClass.ClassCode, classCode.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên chỉ được phép xem tổng quan dashboard của chính mình."
                });
            }

            if (!string.IsNullOrWhiteSpace(courseCode))
            {
                var normCourse = courseCode.Trim();
                var enrolledInCourse = ownStudent?.Enrollments.Any(e =>
                    e.Course != null &&
                    string.Equals(e.Course.CourseCode, normCourse, StringComparison.OrdinalIgnoreCase)) ?? false;

                if (!enrolledInCourse)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Sinh viên không có quyền xem dữ liệu học phần không đăng ký."
                    });
                }
            }
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            if (!string.IsNullOrWhiteSpace(classCode))
            {
                var classExists = await _db.AcademicClasses.AsNoTracking().AnyAsync(c => c.ClassCode == classCode.Trim(), ct);
                if (classExists && !await IsLecturerAssignedToClassAsync(userId, classCode, ct))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Giảng viên không có quyền xem dữ liệu tổng quan của lớp không phụ trách."
                    });
                }
            }

            if (!string.IsNullOrWhiteSpace(courseCode))
            {
                var course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.CourseCode == courseCode.Trim(), ct);
                if (course != null && course.LecturerUserId != userId)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Giảng viên không có quyền xem tổng quan của học phần do giảng viên khác phụ trách."
                    });
                }
            }
        }

        // Load students with enrollments & classes
        var studentsQuery = _db.Students
            .AsNoTracking()
            .Include(s => s.User)
            .Include(s => s.AcademicClass)
            .Include(s => s.Enrollments)
                .ThenInclude(e => e.Course)
            .Include(s => s.Enrollments)
                .ThenInclude(e => e.Grades)
                    .ThenInclude(g => g.Assignment)
            .AsQueryable();

        if (roleCode == RoleCodes.Student)
        {
            // Strict personal data scope: STUDENT only ever queries their own Student record
            studentsQuery = studentsQuery.Where(s => s.UserId == userId);
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            studentsQuery = studentsQuery.Where(s =>
                s.AcademicClass.AdvisorUserId == userId ||
                s.Enrollments.Any(e => e.Course.LecturerUserId == userId));
        }

        if (!string.IsNullOrWhiteSpace(classCode))
        {
            var normClass = classCode.Trim();
            studentsQuery = studentsQuery.Where(s => s.AcademicClass.ClassCode == normClass);
        }

        var allStudentsInScope = await studentsQuery
            .OrderBy(s => s.StudentCode)
            .ToListAsync(ct);

        var studentSummaries = allStudentsInScope.Select(s =>
        {
            var graded = s.Enrollments
                .Where(e => e.TotalScore.HasValue && e.Course != null)
                .Select(e => (e.TotalScore!.Value, e.Course.Credits))
                .ToList();
            var (gpa4, gpa10, credits, status) = graded.Count > 0
                ? AcademicP2Seeder.CalculateStudentGpa(graded)
                : (s.CurrentGpa, Math.Round(s.CurrentGpa * 2.5, 2), s.TotalCredits, s.AcademicStatus);

            var avgAttendance = s.Enrollments.Count > 0
                ? Math.Round(s.Enrollments.Average(e => e.AttendanceRate), 1)
                : 100.0;

            var lowestCourse = s.Enrollments
                .Where(e => e.TotalScore.HasValue && e.Course != null)
                .OrderBy(e => e.TotalScore!.Value)
                .FirstOrDefault();

            return new
            {
                Student = s,
                StudentId = s.Id.ToString(),
                StudentCode = s.StudentCode,
                FullName = s.User?.FullName ?? string.Empty,
                DateOfBirth = s.DateOfBirth,
                Gender = s.Gender,
                ClassCode = s.AcademicClass?.ClassCode ?? string.Empty,
                ClassName = s.AcademicClass?.ClassName ?? string.Empty,
                Department = s.AcademicClass?.Department ?? s.Major,
                Gpa4 = gpa4,
                Gpa10 = gpa10,
                TotalCredits = credits,
                AcademicStatus = status,
                AttendanceRate = avgAttendance,
                LowestCourseCode = lowestCourse?.Course?.CourseCode,
                LowestCourseName = lowestCourse?.Course?.CourseName,
                LowestCourseScore = lowestCourse?.TotalScore
            };
        })
        .OrderByDescending(x => x.Gpa10)
        .ThenByDescending(x => x.Gpa4)
        .ToList();

        // Courses in scope
        var coursesQuery = _db.Courses
            .AsNoTracking()
            .Include(c => c.LecturerUser)
            .Include(c => c.Enrollments)
                .ThenInclude(e => e.Student)
                    .ThenInclude(s => s.AcademicClass)
            .Include(c => c.Assignments)
                .ThenInclude(a => a.Grades)
            .AsQueryable();

        if (roleCode == RoleCodes.Lecturer)
        {
            coursesQuery = coursesQuery.Where(c => c.LecturerUserId == userId);
        }
        else if (roleCode == RoleCodes.Student)
        {
            coursesQuery = coursesQuery.Where(c => c.Enrollments.Any(e => e.Student.UserId == userId));
        }

        if (!string.IsNullOrWhiteSpace(courseCode))
        {
            var normCourse = courseCode.Trim();
            coursesQuery = coursesQuery.Where(c => c.CourseCode == normCourse);
        }

        if (!string.IsNullOrWhiteSpace(semester))
        {
            var normSem = semester.Trim();
            coursesQuery = coursesQuery.Where(c => c.Semester == normSem);
        }

        var coursesInScope = await coursesQuery.OrderBy(c => c.CourseCode).ToListAsync(ct);

        var courseSummaries = coursesInScope.Select(c =>
        {
            IEnumerable<Enrollment> enrollmentPool = c.Enrollments;
            if (roleCode == RoleCodes.Student)
            {
                enrollmentPool = enrollmentPool.Where(e => e.Student != null && e.Student.UserId == userId);
            }
            if (!string.IsNullOrWhiteSpace(classCode))
            {
                enrollmentPool = enrollmentPool.Where(e => e.Student?.AcademicClass?.ClassCode == classCode.Trim());
            }

            var scopedEnrollments = enrollmentPool.ToList();
            var graded = scopedEnrollments.Where(e => e.TotalScore.HasValue).ToList();
            var avgScore10 = graded.Count > 0 ? Math.Round(graded.Average(e => e.TotalScore!.Value), 2) : 0.0;
            var passRate = graded.Count > 0
                ? Math.Round(graded.Count(e => e.IsPassed == true || e.TotalScore!.Value >= 4.0) * 100.0 / graded.Count, 1)
                : 0.0;

            var scopedEnrollmentIds = scopedEnrollments.Select(e => e.Id).ToHashSet();
            var allGrades = c.Assignments
                .SelectMany(a => a.Grades)
                .Where(g => roleCode != RoleCodes.Student || scopedEnrollmentIds.Contains(g.EnrollmentId))
                .ToList();
            var gradedAssignments = allGrades.Count(g => g.Status == GradeSubmissionStatuses.Graded);
            var gradedRate = allGrades.Count > 0
                ? Math.Round(gradedAssignments * 100.0 / allGrades.Count, 1)
                : 0.0;

            return new
            {
                courseId = c.Id.ToString(),
                courseCode = c.CourseCode,
                courseName = c.CourseName,
                credits = c.Credits,
                semester = c.Semester,
                department = c.Department,
                lecturerName = c.LecturerUser?.FullName ?? "Giảng viên bộ môn",
                scheduleInfo = c.ScheduleInfo,
                enrolledCount = scopedEnrollments.Count,
                averageScore10 = avgScore10,
                passRate,
                assignmentCount = c.Assignments.Count,
                gradedRate
            };
        }).ToList();

        // Classes in scope
        var classesQuery = _db.AcademicClasses
            .AsNoTracking()
            .Include(c => c.AdvisorUser)
            .AsQueryable();

        if (roleCode == RoleCodes.Lecturer)
        {
            classesQuery = classesQuery.Where(c =>
                c.AdvisorUserId == userId ||
                c.Schedules.Any(sch => sch.LecturerUserId == userId) ||
                c.Students.Any(st => st.Enrollments.Any(e => e.Course.LecturerUserId == userId)));
        }
        else if (roleCode == RoleCodes.Student)
        {
            classesQuery = classesQuery.Where(c => c.Students.Any(st => st.UserId == userId));
        }

        var classesInScope = await classesQuery.OrderBy(c => c.ClassCode).ToListAsync(ct);

        var classSummaries = classesInScope.Select(c =>
        {
            var cStudents = studentSummaries.Where(s => s.ClassCode == c.ClassCode).ToList();
            var cGradedEnrollments = cStudents
                .SelectMany(s => s.Student.Enrollments)
                .Where(e => e.TotalScore.HasValue)
                .ToList();
            var cPassRate = cGradedEnrollments.Count > 0
                ? Math.Round(cGradedEnrollments.Count(e => e.IsPassed == true || e.TotalScore!.Value >= 4.0) * 100.0 / cGradedEnrollments.Count, 1)
                : 0.0;
            return new
            {
                classId = c.Id.ToString(),
                classCode = c.ClassCode,
                className = c.ClassName,
                department = c.Department,
                cohortYear = c.CohortYear,
                advisorName = c.AdvisorUser?.FullName ?? "Chưa phân công",
                studentCount = cStudents.Count,
                averageGpa4 = cStudents.Count > 0 ? Math.Round(cStudents.Average(s => s.Gpa4), 2) : 0.0,
                averageGpa10 = cStudents.Count > 0 ? Math.Round(cStudents.Average(s => s.Gpa10), 2) : 0.0,
                honorCount = cStudents.Count(s => s.AcademicStatus == AcademicStatuses.Honors),
                normalCount = cStudents.Count(s => s.AcademicStatus == AcademicStatuses.Normal),
                warningCount = cStudents.Count(s => s.AcademicStatus == AcademicStatuses.Warning),
                passRate = cPassRate
            };
        }).ToList();

        // Schedules in scope
        var schedulesQuery = _db.TeachingSchedules
            .AsNoTracking()
            .Include(s => s.Course)
            .Include(s => s.AcademicClass)
            .Include(s => s.LecturerUser)
            .AsQueryable();

        if (roleCode == RoleCodes.Student)
        {
            var myStudent = studentSummaries.FirstOrDefault(s => s.Student.UserId == userId);
            schedulesQuery = myStudent != null
                ? schedulesQuery.Where(s => s.AcademicClassId == myStudent.Student.AcademicClassId)
                : schedulesQuery.Where(_ => false);
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            schedulesQuery = schedulesQuery.Where(s => s.LecturerUserId == userId || s.AcademicClass.AdvisorUserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(classCode))
        {
            var normClass = classCode.Trim();
            schedulesQuery = schedulesQuery.Where(s => s.AcademicClass.ClassCode == normClass);
        }

        var schedules = await schedulesQuery
            .OrderBy(s => s.DayOrder)
            .ThenBy(s => s.StartTime)
            .Select(s => new
            {
                scheduleId = s.Id.ToString(),
                dayOfWeekCode = s.DayOfWeekCode,
                dayOrder = s.DayOrder,
                sessionPeriod = s.SessionPeriod,
                sessionTitle = s.SessionTitle,
                courseCode = s.Course.CourseCode,
                courseName = s.Course.CourseName,
                classCode = s.AcademicClass.ClassCode,
                className = s.AcademicClass.ClassName,
                lecturerName = s.LecturerUser.FullName,
                startTime = s.StartTime,
                endTime = s.EndTime,
                room = s.Room,
                semester = s.Semester
            })
            .ToListAsync(ct);

        // Notifications for W14
        var notifications = await _db.Notifications
            .AsNoTracking()
            .Where(n => n.TargetRole == "ALL" || n.TargetRole == roleCode)
            .OrderByDescending(n => n.CreatedAt)
            .Take(10)
            .Select(n => new
            {
                notificationId = n.Id.ToString(),
                title = n.Title,
                content = n.Content,
                category = n.Category,
                targetClassCode = n.TargetClassCode,
                createdAt = n.CreatedAt
            })
            .ToListAsync(ct);

        // Build student-specific profile when role == STUDENT (or for highest student highlight)
        var currentStudentSummary = roleCode == RoleCodes.Student
            ? studentSummaries.FirstOrDefault(s => s.Student.UserId == userId)
            : studentSummaries.FirstOrDefault();

        object? myProfile = null;
        if (currentStudentSummary != null)
        {
            var st = currentStudentSummary.Student;
            var rankIndex = studentSummaries.FindIndex(x => x.StudentCode == st.StudentCode) + 1;

            var classCourseAvgMap = await _db.Enrollments
                .AsNoTracking()
                .Include(e => e.Course)
                .Include(e => e.Student)
                .Where(e => e.Student.AcademicClassId == st.AcademicClassId && e.TotalScore.HasValue)
                .GroupBy(e => e.Course.CourseCode)
                .Select(g => new { CourseCode = g.Key, Avg = Math.Round(g.Average(x => x.TotalScore!.Value), 2) })
                .ToDictionaryAsync(x => x.CourseCode, x => x.Avg, StringComparer.OrdinalIgnoreCase, ct);

            myProfile = new
            {
                studentId = st.Id.ToString(),
                studentCode = st.StudentCode,
                fullName = currentStudentSummary.FullName,
                dateOfBirth = st.DateOfBirth,
                gender = st.Gender,
                classCode = currentStudentSummary.ClassCode,
                className = currentStudentSummary.ClassName,
                department = currentStudentSummary.Department,
                currentGpa = currentStudentSummary.Gpa4,
                gpa10 = currentStudentSummary.Gpa10,
                totalCredits = currentStudentSummary.TotalCredits,
                targetCredits = st.Enrollments.Where(e => e.Course != null).Sum(e => e.Course.Credits) is var enrolledCredits && enrolledCredits > 0
                    ? enrolledCredits
                    : 15,
                academicStatus = currentStudentSummary.AcademicStatus,
                attendanceRate = currentStudentSummary.AttendanceRate,
                classRank = rankIndex,
                classSize = studentSummaries.Count,
                courses = st.Enrollments
                    .Where(e => e.Course != null)
                    .OrderBy(e => e.Course.CourseCode)
                    .Select(e => new
                    {
                        courseCode = e.Course.CourseCode,
                        courseName = e.Course.CourseName,
                        credits = e.Course.Credits,
                        midtermScore = e.MidtermScore,
                        finalScore = e.FinalScore,
                        totalScore = e.TotalScore,
                        gradePoint4 = e.TotalScore.HasValue ? AcademicP2Seeder.ConvertScore10ToGradePoint4(e.TotalScore.Value) : (double?)null,
                        classAverageScore = classCourseAvgMap.TryGetValue(e.Course.CourseCode, out var cAvg) ? cAvg : e.TotalScore,
                        letterGrade = e.LetterGrade,
                        attendanceRate = e.AttendanceRate,
                        isPassed = e.IsPassed
                    }).ToList()
            };
        }

        // Top students & Follow-up / Warning students (for W03 & W08)
        var topStudents = studentSummaries
            .Select((s, idx) => new
            {
                rank = idx + 1,
                studentCode = s.StudentCode,
                fullName = s.FullName,
                dateOfBirth = s.DateOfBirth,
                gender = s.Gender,
                classCode = s.ClassCode,
                gpa4 = s.Gpa4,
                gpa10 = s.Gpa10,
                totalCredits = s.TotalCredits,
                academicStatus = s.AcademicStatus
            })
            .ToList();

        var followUpStudents = studentSummaries
            .Where(s =>
                ExperimentAnswerValidationService.IsStudentHighRisk(s.Student) ||
                s.Gpa10 < 7.0 ||
                (s.LowestCourseScore.HasValue && s.LowestCourseScore.Value <= 6.0))
            .OrderByDescending(s => ExperimentAnswerValidationService.IsStudentHighRisk(s.Student))
            .ThenBy(s => s.Gpa10)
            .Select(s =>
            {
                bool isHighRisk = ExperimentAnswerValidationService.IsStudentHighRisk(s.Student);
                int failedCourseCount = s.Student.Enrollments.Count(e => e.IsPassed == false || (e.TotalScore.HasValue && e.TotalScore.Value < 4.0));
                return new
                {
                    studentCode = s.StudentCode,
                    fullName = s.FullName,
                    classCode = s.ClassCode,
                    gpa4 = s.Gpa4,
                    gpa10 = s.Gpa10,
                    academicStatus = s.AcademicStatus,
                    isHighRisk,
                    failedCourseCount,
                    attendanceRate = s.AttendanceRate,
                    lowestCourseCode = s.LowestCourseCode,
                    lowestCourseName = s.LowestCourseName,
                    lowestCourseScore = s.LowestCourseScore,
                    note = isHighRisk
                        ? $"Cảnh báo nguy cơ cao (GPA {s.Gpa4:0.00}, CC {s.AttendanceRate:0.#}%, {failedCourseCount} môn < 4.0)"
                        : $"Cần củng cố học phần {s.LowestCourseCode} ({s.LowestCourseScore:0.0} điểm)"
                };
            })
            .ToList();

        int atRiskCount = studentSummaries.Count(s => ExperimentAnswerValidationService.IsStudentHighRisk(s.Student));

        var avgGpa4All = studentSummaries.Count > 0 ? Math.Round(studentSummaries.Average(s => s.Gpa4), 2) : 0.0;
        var avgGpa10All = studentSummaries.Count > 0 ? Math.Round(studentSummaries.Average(s => s.Gpa10), 2) : 0.0;
        var allEnrollmentsInScope = studentSummaries.SelectMany(s => s.Student.Enrollments).ToList();
        var gradedEnrollmentsInScope = allEnrollmentsInScope.Where(e => e.TotalScore.HasValue).ToList();
        var computedPassRate = gradedEnrollmentsInScope.Count > 0
            ? Math.Round(gradedEnrollmentsInScope.Count(e => e.IsPassed == true || e.TotalScore!.Value >= 4.0) * 100.0 / gradedEnrollmentsInScope.Count, 1)
            : 0.0;
        var computedCompletionRate = allEnrollmentsInScope.Count > 0
            ? Math.Round(gradedEnrollmentsInScope.Count * 100.0 / allEnrollmentsInScope.Count, 1)
            : 0.0;

        return Ok(new
        {
            role = roleCode,
            semester = semester ?? AcademicP2Seeder.DefaultSemester,
            kpis = new
            {
                totalStudents = studentSummaries.Count,
                totalClasses = classSummaries.Count,
                totalCourses = courseSummaries.Count,
                averageGpa4 = avgGpa4All,
                averageGpa10 = avgGpa10All,
                passRate = computedPassRate,
                completionRate = computedCompletionRate,
                honorCount = studentSummaries.Count(s => s.AcademicStatus == AcademicStatuses.Honors),
                normalCount = studentSummaries.Count(s => s.AcademicStatus == AcademicStatuses.Normal),
                warningCount = studentSummaries.Count(s => s.AcademicStatus == AcademicStatuses.Warning),
                atRiskCount,
                followUpCount = followUpStudents.Count
            },
            classSummaries,
            courseSummaries,
            topStudents,
            followUpStudents,
            studentProfile = myProfile,
            schedules,
            notifications
        });
    }

    /// <summary>
    /// GET /api/dashboard/statistics
    /// Thống kê phân bố điểm chữ, điểm trung bình theo học phần và so sánh GPA phục vụ biểu đồ W02, W04, W06, W13.
    /// </summary>
    [HttpGet("statistics")]
    public async Task<IActionResult> GetDashboardStatistics(
        [FromQuery] string? classCode = null,
        [FromQuery] string? semester = null,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (roleCode == RoleCodes.Student && !string.IsNullOrWhiteSpace(classCode))
        {
            var ownClass = await _db.Students
                .AsNoTracking()
                .Where(s => s.UserId == userId)
                .Select(s => s.AcademicClass.ClassCode)
                .FirstOrDefaultAsync(ct);

            if (!string.Equals(ownClass, classCode.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên không có quyền xem thống kê của lớp khác."
                });
            }
        }
        else if (roleCode == RoleCodes.Lecturer && !string.IsNullOrWhiteSpace(classCode))
        {
            var classExists = await _db.AcademicClasses.AsNoTracking().AnyAsync(c => c.ClassCode == classCode.Trim(), ct);
            if (classExists && !await IsLecturerAssignedToClassAsync(userId, classCode, ct))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Giảng viên không có quyền xem thống kê của lớp không phụ trách."
                });
            }
        }

        var enrollmentsQuery = _db.Enrollments
            .AsNoTracking()
            .Include(e => e.Course)
            .Include(e => e.Student)
                .ThenInclude(s => s.User)
            .Include(e => e.Student)
                .ThenInclude(s => s.AcademicClass)
            .Where(e => e.TotalScore.HasValue);

        if (roleCode == RoleCodes.Student)
        {
            // Strict personal data scope: STUDENT only sees their own enrollment statistics
            enrollmentsQuery = enrollmentsQuery.Where(e => e.Student.UserId == userId);
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            enrollmentsQuery = enrollmentsQuery.Where(e =>
                e.Course.LecturerUserId == userId ||
                e.Student.AcademicClass.AdvisorUserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(classCode))
        {
            var normClass = classCode.Trim();
            enrollmentsQuery = enrollmentsQuery.Where(e => e.Student.AcademicClass.ClassCode == normClass);
        }

        if (!string.IsNullOrWhiteSpace(semester))
        {
            var normSem = semester.Trim();
            enrollmentsQuery = enrollmentsQuery.Where(e => e.Course.Semester == normSem);
        }

        var enrollments = await enrollmentsQuery.ToListAsync(ct);

        var letterOrder = new[] { "A+", "A", "B+", "B", "C+", "C", "D+", "D", "F" };
        var letterDistribution = letterOrder.Select(letter =>
        {
            var count = enrollments.Count(e =>
                string.Equals(e.LetterGrade ?? AcademicP2Seeder.ConvertScore10ToLetterGrade(e.TotalScore!.Value), letter, StringComparison.OrdinalIgnoreCase));
            var percentage = enrollments.Count > 0 ? Math.Round(count * 100.0 / enrollments.Count, 1) : 0.0;
            return new
            {
                letterGrade = letter,
                count,
                percentage
            };
        }).ToList();

        var courseStatistics = enrollments
            .GroupBy(e => new { e.Course.CourseCode, e.Course.CourseName, e.Course.Credits })
            .OrderBy(g => g.Key.CourseCode)
            .Select(g => new
            {
                courseCode = g.Key.CourseCode,
                courseName = g.Key.CourseName,
                credits = g.Key.Credits,
                studentCount = g.Count(),
                averageScore10 = Math.Round(g.Average(x => x.TotalScore!.Value), 2),
                minScore10 = g.Min(x => x.TotalScore!.Value),
                maxScore10 = g.Max(x => x.TotalScore!.Value),
                passRate = Math.Round(g.Count(x => x.TotalScore!.Value >= 4.0) * 100.0 / g.Count(), 1),
                highAchieverCount = g.Count(x => x.TotalScore!.Value >= 8.0)
            })
            .ToList();

        var studentRanking = enrollments
            .GroupBy(e => new
            {
                e.Student.StudentCode,
                FullName = e.Student.User != null ? e.Student.User.FullName : string.Empty,
                e.Student.DateOfBirth,
                e.Student.Gender,
                ClassCode = e.Student.AcademicClass != null ? e.Student.AcademicClass.ClassCode : string.Empty
            })
            .Select(g =>
            {
                var (gpa4, gpa10, credits, status) = AcademicP2Seeder.CalculateStudentGpa(
                    g.Select(x => (x.TotalScore!.Value, x.Course.Credits)));
                return new
                {
                    studentCode = g.Key.StudentCode,
                    fullName = g.Key.FullName,
                    dateOfBirth = g.Key.DateOfBirth,
                    gender = g.Key.Gender,
                    classCode = g.Key.ClassCode,
                    gpa4,
                    gpa10,
                    totalCredits = credits,
                    academicStatus = status
                };
            })
            .OrderByDescending(s => s.gpa10)
            .ThenByDescending(s => s.gpa4)
            .ToList();

        return Ok(new
        {
            totalEnrollments = enrollments.Count,
            letterDistribution,
            courseStatistics,
            studentRanking
        });
    }

    /// <summary>
    /// GET /api/dashboard/grades
    /// Bảng điểm chi tiết và so sánh điểm cá nhân với điểm trung bình lớp (W06, W10, W13).
    /// </summary>
    [HttpGet("grades")]
    public async Task<IActionResult> GetDashboardGrades(
        [FromQuery] string? studentCode = null,
        [FromQuery] string? classCode = null,
        [FromQuery] string? courseCode = null,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (roleCode == RoleCodes.Student)
        {
            var ownStudent = await _db.Students
                .AsNoTracking()
                .Include(s => s.AcademicClass)
                .FirstOrDefaultAsync(s => s.UserId == userId, ct);

            if (!string.IsNullOrWhiteSpace(studentCode) &&
                (ownStudent == null || !string.Equals(ownStudent.StudentCode, studentCode.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên chỉ được phép xem bảng điểm dashboard của chính mình."
                });
            }

            if (!string.IsNullOrWhiteSpace(classCode) &&
                (ownStudent?.AcademicClass == null || !string.Equals(ownStudent.AcademicClass.ClassCode, classCode.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên không có quyền xem bảng điểm của lớp khác."
                });
            }

            studentCode = ownStudent?.StudentCode;
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            if (!string.IsNullOrWhiteSpace(classCode))
            {
                var classExists = await _db.AcademicClasses.AsNoTracking().AnyAsync(c => c.ClassCode == classCode.Trim(), ct);
                if (classExists && !await IsLecturerAssignedToClassAsync(userId, classCode, ct))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Giảng viên không có quyền xem bảng điểm của lớp không phụ trách."
                    });
                }
            }

            if (!string.IsNullOrWhiteSpace(courseCode))
            {
                var course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.CourseCode == courseCode.Trim(), ct);
                if (course != null && course.LecturerUserId != userId)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Giảng viên không có quyền xem bảng điểm của học phần do giảng viên khác phụ trách."
                    });
                }
            }
        }

        // Compute class average per course strictly within caller's authorized scope
        var averagesQuery = _db.Enrollments
            .AsNoTracking()
            .Where(e => e.TotalScore.HasValue);

        if (roleCode == RoleCodes.Student)
        {
            averagesQuery = averagesQuery.Where(e => e.Student.UserId == userId);
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            averagesQuery = averagesQuery.Where(e =>
                e.Course.LecturerUserId == userId ||
                e.Student.AcademicClass.AdvisorUserId == userId);
        }

        var classAverages = await averagesQuery
            .GroupBy(e => e.Course.CourseCode)
            .Select(g => new
            {
                CourseCode = g.Key,
                AverageScore = Math.Round(g.Average(x => x.TotalScore!.Value), 2)
            })
            .ToDictionaryAsync(x => x.CourseCode, x => x.AverageScore, StringComparer.OrdinalIgnoreCase, ct);

        var query = _db.Enrollments
            .AsNoTracking()
            .Include(e => e.Student)
                .ThenInclude(s => s.User)
            .Include(e => e.Student)
                .ThenInclude(s => s.AcademicClass)
            .Include(e => e.Course)
            .AsQueryable();

        if (roleCode == RoleCodes.Student)
        {
            // Always filter by authenticated userId so unlinked student accounts never bypass filtering
            query = query.Where(e => e.Student.UserId == userId);
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            query = query.Where(e =>
                e.Course.LecturerUserId == userId ||
                e.Student.AcademicClass.AdvisorUserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(studentCode))
        {
            var normStudent = studentCode.Trim();
            query = query.Where(e => e.Student.StudentCode == normStudent);
        }

        if (!string.IsNullOrWhiteSpace(classCode))
        {
            var normClass = classCode.Trim();
            query = query.Where(e => e.Student.AcademicClass.ClassCode == normClass);
        }

        if (!string.IsNullOrWhiteSpace(courseCode))
        {
            var normCourse = courseCode.Trim();
            query = query.Where(e => e.Course.CourseCode == normCourse);
        }

        var enrollments = await query
            .OrderBy(e => e.Student.StudentCode)
            .ThenBy(e => e.Course.CourseCode)
            .ToListAsync(ct);

        var items = enrollments.Select(e => new
        {
            enrollmentId = e.Id.ToString(),
            studentCode = e.Student.StudentCode,
            studentName = e.Student.User?.FullName ?? string.Empty,
            classCode = e.Student.AcademicClass?.ClassCode ?? string.Empty,
            courseCode = e.Course.CourseCode,
            courseName = e.Course.CourseName,
            credits = e.Course.Credits,
            semester = e.Course.Semester,
            midtermScore = e.MidtermScore,
            finalScore = e.FinalScore,
            totalScore = e.TotalScore,
            gradePoint4 = e.TotalScore.HasValue ? AcademicP2Seeder.ConvertScore10ToGradePoint4(e.TotalScore.Value) : (double?)null,
            letterGrade = e.LetterGrade,
            classAverageScore = classAverages.TryGetValue(e.Course.CourseCode, out var avg) ? avg : e.TotalScore,
            isPassed = e.IsPassed
        }).ToList();

        return Ok(new
        {
            totalCount = items.Count,
            classAverages,
            items
        });
    }

    /// <summary>
    /// GET /api/dashboard/assignments
    /// Tiến độ bài tập và chấm điểm cho Giảng viên (W07) và Sinh viên (W11).
    /// </summary>
    [HttpGet("assignments")]
    public async Task<IActionResult> GetDashboardAssignments(
        [FromQuery] string? classCode = null,
        [FromQuery] string? courseCode = null,
        CancellationToken ct = default)
    {
        var (userId, _, roleCode) = await User.GetVerifiedUserAndRoleAsync(_db, ct);

        if (roleCode == RoleCodes.Student && !string.IsNullOrWhiteSpace(classCode))
        {
            var ownClass = await _db.Students
                .AsNoTracking()
                .Where(s => s.UserId == userId)
                .Select(s => s.AcademicClass.ClassCode)
                .FirstOrDefaultAsync(ct);

            if (!string.Equals(ownClass, classCode.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    message = "Sinh viên không có quyền xem tiến độ bài tập của lớp khác."
                });
            }
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            if (!string.IsNullOrWhiteSpace(classCode))
            {
                var classExists = await _db.AcademicClasses.AsNoTracking().AnyAsync(c => c.ClassCode == classCode.Trim(), ct);
                if (classExists && !await IsLecturerAssignedToClassAsync(userId, classCode, ct))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Giảng viên không có quyền xem tiến độ bài tập của lớp không phụ trách."
                    });
                }
            }

            if (!string.IsNullOrWhiteSpace(courseCode))
            {
                var course = await _db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.CourseCode == courseCode.Trim(), ct);
                if (course != null && course.LecturerUserId != userId)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        message = "Giảng viên không có quyền xem tiến độ bài tập của học phần do giảng viên khác phụ trách."
                    });
                }
            }
        }

        var query = _db.Assignments
            .AsNoTracking()
            .Include(a => a.Course)
            .Include(a => a.Grades)
                .ThenInclude(g => g.Enrollment)
                    .ThenInclude(e => e.Student)
                        .ThenInclude(s => s.AcademicClass)
            .AsQueryable();

        if (roleCode == RoleCodes.Student)
        {
            query = query.Where(a => a.Course.Enrollments.Any(e => e.Student.UserId == userId));
        }
        else if (roleCode == RoleCodes.Lecturer)
        {
            query = query.Where(a => a.Course.LecturerUserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(courseCode))
        {
            var normCourse = courseCode.Trim();
            query = query.Where(a => a.Course.CourseCode == normCourse);
        }

        var assignments = await query
            .OrderBy(a => a.DueDate)
            .ThenBy(a => a.Course.CourseCode)
            .ToListAsync(ct);

        var items = assignments.Select(a =>
        {
            IEnumerable<Grade> gradePool = a.Grades;
            if (roleCode == RoleCodes.Student)
            {
                gradePool = gradePool.Where(g => g.Enrollment?.Student?.UserId == userId);
            }
            if (!string.IsNullOrWhiteSpace(classCode))
            {
                gradePool = gradePool.Where(g => g.Enrollment?.Student?.AcademicClass?.ClassCode == classCode.Trim());
            }

            var scopedGrades = gradePool.ToList();

            var ownGrade = roleCode == RoleCodes.Student
                ? scopedGrades.FirstOrDefault()
                : null;

            var totalCount = scopedGrades.Count;
            var gradedCount = scopedGrades.Count(g => g.Status == GradeSubmissionStatuses.Graded);
            var completionPercent = totalCount > 0 ? Math.Round(gradedCount * 100.0 / totalCount, 1) : 0.0;

            return new
            {
                assignmentId = a.Id.ToString(),
                courseId = a.CourseId.ToString(),
                courseCode = a.Course.CourseCode,
                courseName = a.Course.CourseName,
                title = a.Title,
                dueDate = a.DueDate,
                maxScore = a.MaxScore,
                weightPercent = a.WeightPercent,
                totalSubmissions = totalCount,
                gradedCount,
                pendingCount = totalCount - gradedCount,
                completionPercent,
                myStatus = ownGrade?.Status ?? GradeSubmissionStatuses.Graded,
                myScore = ownGrade?.Score
            };
        }).ToList();

        return Ok(new
        {
            role = roleCode,
            totalCount = items.Count,
            items
        });
    }

    /// <summary>
    /// Phase 1.6 Backend Experiment Lock: resolves the active server-controlled CurrentCondition
    /// for non-coordinator participants in an IN_PROGRESS ExperimentSession.
    /// </summary>
    private async Task<string?> ResolveActiveLockedExperimentConditionAsync(
        Guid userId,
        string roleCode,
        CancellationToken ct)
    {
        // Phase 4.4 (B5 / F3-08): Only ADMIN bypasses controlled-session lock so LEADERSHIP participants are properly locked.
        if (roleCode == RoleCodes.Admin)
        {
            return null;
        }

        var participantCode = await _db.ExperimentSubjectMappings
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .Select(m => m.ParticipantCode)
            .FirstOrDefaultAsync(ct);

        if (string.IsNullOrWhiteSpace(participantCode))
        {
            return null;
        }

        var activeSession = await _db.ExperimentSessions
            .AsNoTracking()
            .Where(s => s.ParticipantCode == participantCode && s.Status == ExperimentSessionStatuses.InProgress)
            .OrderByDescending(s => s.StartedAt)
            .Select(s => new { s.CurrentCondition, s.ConditionOrder })
            .FirstOrDefaultAsync(ct);

        if (activeSession == null || string.IsNullOrWhiteSpace(activeSession.CurrentCondition))
        {
            return null;
        }

        return activeSession.CurrentCondition.Trim().ToUpperInvariant();
    }

    public static string MapConditionToLayoutMode(string condition)
    {
        var norm = (condition ?? string.Empty).Trim().ToUpperInvariant();
        return norm switch
        {
            ExperimentConditions.D0 => DashboardModes.D0Fixed,
            ExperimentConditions.D1 => DashboardModes.D1RoleBased,
            ExperimentConditions.D2 or ExperimentConditions.D2Off or ExperimentConditions.D2On => DashboardModes.D2RoleAndBehavior,
            _ => DashboardModes.D1RoleBased
        };
    }
}
