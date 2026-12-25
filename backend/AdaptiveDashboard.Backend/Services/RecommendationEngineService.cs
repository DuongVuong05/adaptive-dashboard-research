using System.Text.Json;
using AdaptiveDashboard.Backend.Controllers;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Entities;
using AdaptiveDashboard.Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Services;

public record WidgetRankingCandidate(
    Guid WidgetId,
    string WidgetCode,
    string WidgetName,
    string Category,
    int RolePriorityOrder,
    bool IsMandatoryForRole,
    double RawImplicitScore,
    double? RawExplicitScore,
    int ViewCount,
    int MeaningfulInteractionCount,
    int FilterInteractionCount,
    int RoleGlobalInteractionCount,
    DateTimeOffset? LastInteractedAt);

public record ComputedWidgetRecommendation(
    Guid RecommendationId,
    Guid BatchId,
    Guid WidgetId,
    string WidgetCode,
    string WidgetTitle,
    string WidgetCategory,
    int Rank,
    double Score,
    double RoleScore,
    double ImplicitScoreNormalized,
    double ExplicitScoreNormalized,
    int MatchPercentage,
    string AlgorithmCode,
    string ModelName,
    string ModelVersion,
    string Status,
    string Reason,
    double? RawExplicitScore = null);

public record RecommendationBatchResult(
    Guid BatchId,
    string Mode,
    string AlgorithmCode,
    string ModelName,
    string ModelVersion,
    IReadOnlyList<ComputedWidgetRecommendation> Recommendations,
    bool IsColdStart = false);

public class RecommendationEngineService
{
    private const double AlphaRoleWeight = 0.4;
    private const double BetaImplicitWeight = 0.4;
    private const double GammaExplicitWeight = 0.2;
    private static readonly double RecencyDecayLambda = Math.Log(2.0) / 7.0; // 7-day half-life
    public const string DefaultWeightsVersion = "QD2-W_BASE-v1.0";

    /// <summary>
    /// Phase 4.4 (QD-3b / PA2): Unified MatchIndex derived strictly from S_stored = RoundToEven(S_raw, 4)
    /// without any artificial 50% floor. Identical across generation and reuse branches.
    /// </summary>
    public static int ComputeMatchIndex(double storedScore) =>
        (int)Math.Round(Math.Clamp(storedScore * 100.0, 0.0, 100.0), 0, MidpointRounding.ToEven);

    /// <summary>
    /// Phase 1.5 Cold-Start Threshold: a user must accumulate at least 2 meaningful
    /// behavioral interactions (or at least 1 explicit rating/like/dislike) before
    /// behavior-adaptive recommendations are generated automatically.
    /// </summary>
    public const int MinColdStartMeaningfulInteractions = 2;

    public static bool IsColdStartUser(IEnumerable<WidgetRankingCandidate> candidates)
    {
        int totalMeaningful = 0;
        bool hasExplicitFeedback = false;

        foreach (var c in candidates)
        {
            totalMeaningful += Math.Max(0, c.MeaningfulInteractionCount);
            if (c.RawExplicitScore.HasValue)
            {
                hasExplicitFeedback = true;
            }
        }

        return !hasExplicitFeedback && totalMeaningful < MinColdStartMeaningfulInteractions;
    }

    private readonly ApplicationDbContext _db;

    public RecommendationEngineService(ApplicationDbContext db)
    {
        _db = db;
    }

    public static bool TryNormalizeAlgorithm(
        string? rawAlgorithm,
        out string canonicalCode,
        out string dbModelName,
        out string dbModelVersion)
    {
        if (string.IsNullOrWhiteSpace(rawAlgorithm))
        {
            canonicalCode = "A3";
            dbModelName = RecommendationModels.HybridWeightedRanking;
            dbModelVersion = "A3-HYBRID_WEIGHTED";
            return true;
        }

        switch (rawAlgorithm.Trim().ToUpperInvariant())
        {
            case "POPULARITY":
            case "POPULARITY_BASED":
            case "POPULARITYBASED":
                canonicalCode = "POPULARITY";
                dbModelName = RecommendationModels.PopularityBased;
                dbModelVersion = "POPULARITY-v1";
                return true;

            case "A0":
            case "ROLE_ONLY":
            case "ROLE_BASED":
            case "ROLEBASED":
                canonicalCode = "A0";
                dbModelName = RecommendationModels.RoleBased;
                dbModelVersion = "A0-ROLE_ONLY";
                return true;

            case "A1":
            case "ROLE_IMPLICIT":
                canonicalCode = "A1";
                dbModelName = RecommendationModels.HybridWeightedRanking;
                dbModelVersion = "A1-ROLE_IMPLICIT";
                return true;

            case "A2":
            case "ROLE_EXPLICIT":
                canonicalCode = "A2";
                dbModelName = RecommendationModels.HybridWeightedRanking;
                dbModelVersion = "A2-ROLE_EXPLICIT";
                return true;

            case "A3":
            case "HYBRID_WEIGHTED":
            case "HYBRIDWEIGHTEDRANKING":
            case "WEIGHTED_RANKING":
            case "ROLE_AWARE_WEIGHTED_RANKING":
                canonicalCode = "A3";
                dbModelName = RecommendationModels.HybridWeightedRanking;
                dbModelVersion = "A3-HYBRID_WEIGHTED";
                return true;

            case "RECENCY_AWARE":
            case "RECENCY":
            case "RECENCY_AWARE_RANKING":
            case "RECENCYAWARERANKING":
                canonicalCode = "RECENCY_AWARE";
                dbModelName = RecommendationModels.RecencyAwareRanking;
                dbModelVersion = "RECENCY_AWARE-v1";
                return true;

            default:
                canonicalCode = string.Empty;
                dbModelName = string.Empty;
                dbModelVersion = string.Empty;
                return false;
        }
    }

    public static double ComputeRoleScore(int rolePriorityOrder)
    {
        int order = Math.Max(1, rolePriorityOrder);
        return Math.Max(0.1, 1.0 - ((order - 1) * 0.15));
    }

    public static double NormalizeImplicitScore(double rawImplicitScore)
    {
        return Math.Clamp(rawImplicitScore / 10.0, 0.0, 1.0);
    }

    public static double NormalizeExplicitScore(double? rawExplicitScore)
    {
        if (!rawExplicitScore.HasValue)
        {
            return 0.5; // Neutral cold-start baseline
        }

        return Math.Clamp((rawExplicitScore.Value + 3.0) / 6.0, 0.0, 1.0);
    }

    /// <summary>
    /// Pure deterministic calculation across all 6 P5 algorithms.
    /// Keeps A3 formula strictly: S(u,w) = 0.4 * R(u,w) + 0.4 * I(u,w) + 0.2 * E(u,w).
    /// </summary>
    public static IReadOnlyList<ComputedWidgetRecommendation> ComputeRankedWidgets(
        IEnumerable<WidgetRankingCandidate> candidates,
        string canonicalAlgorithmCode,
        Guid batchId,
        DateTimeOffset referenceTimeUtc)
    {
        TryNormalizeAlgorithm(canonicalAlgorithmCode, out var algCode, out var modelName, out var modelVersion);

        var candidateList = candidates.ToList();
        if (candidateList.Count == 0)
        {
            return Array.Empty<ComputedWidgetRecommendation>();
        }

        int maxRoleGlobalCount = candidateList.Max(c => Math.Max(0, c.RoleGlobalInteractionCount));

        var scored = new List<(
            WidgetRankingCandidate Candidate,
            double FinalScore,
            double R,
            double I,
            double E,
            string Reason)>();

        foreach (var c in candidateList)
        {
            double r = ComputeRoleScore(c.RolePriorityOrder);
            double i = NormalizeImplicitScore(c.RawImplicitScore);
            double e = NormalizeExplicitScore(c.RawExplicitScore);

            double finalScore;
            string reason;

            switch (algCode)
            {
                case "POPULARITY":
                {
                    if (maxRoleGlobalCount > 0)
                    {
                        double popNorm = (double)Math.Max(0, c.RoleGlobalInteractionCount) / maxRoleGlobalCount;
                        finalScore = (0.7 * popNorm) + (0.3 * r);
                        reason = $"Phổ biến cao trong vai trò ({c.RoleGlobalInteractionCount} lượt tương tác toàn hệ thống, trọng số phổ biến 70%).";
                    }
                    else
                    {
                        finalScore = r;
                        reason = $"Trạng thái khởi đầu (Cold Start 0 tương tác): xếp hạng theo độ ưu tiên vai trò chuẩn (#{c.RolePriorityOrder}).";
                    }
                    break;
                }

                case "A0":
                {
                    finalScore = r;
                    reason = $"[A0 Role-only] Xếp hạng thuần theo thứ tự ưu tiên chuẩn của vai trò (Thứ tự #{c.RolePriorityOrder}, R={r:0.00}).";
                    break;
                }

                case "A1":
                {
                    finalScore = (0.5 * r) + (0.5 * i);
                    reason = c.MeaningfulInteractionCount > 0 || c.ViewCount > 0
                        ? $"[A1 Role+Implicit] Kết hợp ưu tiên vai trò (R={r:0.00}) và hành vi ngầm định ({c.MeaningfulInteractionCount} thao tác, I={i:0.00})."
                        : $"[A1 Role+Implicit] Chưa có hành vi ngầm định (I=0.00), giữ thứ tự theo vai trò (R={r:0.00}).";
                    break;
                }

                case "A2":
                {
                    finalScore = (0.5 * r) + (0.5 * e);
                    reason = c.RawExplicitScore.HasValue
                        ? $"[A2 Role+Explicit] Kết hợp ưu tiên vai trò (R={r:0.00}) và phản hồi tường minh của bạn (E={e:0.00})."
                        : $"[A2 Role+Explicit] Phản hồi tường minh trung lập (E=0.50), ưu tiên theo vai trò (R={r:0.00}).";
                    break;
                }

                case "RECENCY_AWARE":
                {
                    double daysElapsed = c.LastInteractedAt.HasValue
                        ? Math.Max(0.0, (referenceTimeUtc - c.LastInteractedAt.Value.ToUniversalTime()).TotalDays)
                        : 0.0;
                    // Phase 4.2B (Batch B): Neutral decayFactor = 1.0 when LastInteractedAt is null (avoids treating missing timestamp as infinite decay).
                    // For cold-start rows with i == 0, iDecayed remains 0.0.
                    double decayFactor = c.LastInteractedAt.HasValue
                        ? Math.Exp(-RecencyDecayLambda * daysElapsed)
                        : 1.0;
                    double iDecayed = i * decayFactor;
                    finalScore = (AlphaRoleWeight * r) + (BetaImplicitWeight * iDecayed) + (GammaExplicitWeight * e);
                    reason = c.LastInteractedAt.HasValue
                        ? $"[Recency-aware] Tương tác cách đây {daysElapsed:0.1} ngày (hệ số suy giảm {decayFactor:0.00}, I_decay={iDecayed:0.00}, R={r:0.00}, E={e:0.00})."
                        : $"[Recency-aware] Chưa có tương tác gần đây, xếp hạng theo chuẩn vai trò (R={r:0.00}, E={e:0.00}).";
                    break;
                }

                case "A3":
                default:
                {
                    // Exact core formula: S(u,w) = 0.4 * R(u,w) + 0.4 * I(u,w) + 0.2 * E(u,w)
                    finalScore = (AlphaRoleWeight * r) + (BetaImplicitWeight * i) + (GammaExplicitWeight * e);

                    // Phase 1.5 Faithful Explanation: always reflect actual scoring drivers accurately
                    if (c.RawExplicitScore.HasValue && c.RawExplicitScore.Value < 0)
                    {
                        reason = $"[A3 Hybrid] Hạ mức ưu tiên do phản hồi không phù hợp trực tiếp từ bạn (R={r:0.00}, I={i:0.00}, E={e:0.00}).";
                    }
                    else if (c.RawExplicitScore.HasValue && c.RawExplicitScore.Value > 0 && c.MeaningfulInteractionCount == 0)
                    {
                        reason = $"[A3 Hybrid] Tăng ưu tiên nhờ phản hồi tích cực trực tiếp từ bạn (R={r:0.00}, I={i:0.00}, E={e:0.00}).";
                    }
                    else if (c.FilterInteractionCount > 0)
                    {
                        reason = c.RawExplicitScore.HasValue
                            ? $"[A3 Hybrid] Ưu tiên cao do bạn đã lọc dữ liệu {c.FilterInteractionCount} lần và có phản hồi cá nhân (R={r:0.00}, I={i:0.00}, E={e:0.00})."
                            : $"[A3 Hybrid] Ưu tiên cao do bạn đã lọc dữ liệu {c.FilterInteractionCount} lần (R={r:0.00}, I={i:0.00}, E={e:0.00} trung tính).";
                    }
                    else if (c.MeaningfulInteractionCount > 0)
                    {
                        reason = c.RawExplicitScore.HasValue
                            ? $"[A3 Hybrid] Đề xuất dựa trên {c.MeaningfulInteractionCount} thao tác có ý nghĩa và phản hồi cá nhân (R={r:0.00}, I={i:0.00}, E={e:0.00})."
                            : $"[A3 Hybrid] Đề xuất dựa trên {c.MeaningfulInteractionCount} thao tác có ý nghĩa theo hành vi của bạn (R={r:0.00}, I={i:0.00}, E={e:0.00} trung tính).";
                    }
                    else if (c.IsMandatoryForRole)
                    {
                        reason = $"[A3 Hybrid] Widget cốt lõi bắt buộc theo chuẩn vai trò đào tạo (#{c.RolePriorityOrder}, R={r:0.00}, E={e:0.00}).";
                    }
                    else
                    {
                        reason = $"[A3 Hybrid] Xếp hạng theo chuẩn vai trò (chưa có tương tác riêng: 0.4R + 0.4I + 0.2E = {finalScore:0.000}).";
                    }
                    break;
                }
            }

            scored.Add((c, finalScore, r, i, e, reason));
        }

        var ordered = scored
            .OrderByDescending(x => Math.Round(x.FinalScore, 6))
            .ThenBy(x => x.Candidate.RolePriorityOrder)
            .ThenBy(x => x.Candidate.WidgetCode)
            .ToList();

        var results = new List<ComputedWidgetRecommendation>(ordered.Count);
        for (int idx = 0; idx < ordered.Count; idx++)
        {
            var item = ordered[idx];
            // Phase 4.4 (QD-3b): S_stored = RoundToEven(S_raw, 4); MatchIndex = RoundToEven(Clamp(S_stored * 100, 0, 100), 0)
            double storedScore = Math.Round(item.FinalScore, 4, MidpointRounding.ToEven);
            int matchPct = ComputeMatchIndex(storedScore);
            results.Add(new ComputedWidgetRecommendation(
                RecommendationId: Guid.NewGuid(),
                BatchId: batchId,
                WidgetId: item.Candidate.WidgetId,
                WidgetCode: item.Candidate.WidgetCode,
                WidgetTitle: item.Candidate.WidgetName,
                WidgetCategory: item.Candidate.Category.ToUpperInvariant(),
                Rank: idx + 1,
                Score: storedScore,
                RoleScore: Math.Round(item.R, 4, MidpointRounding.ToEven),
                ImplicitScoreNormalized: Math.Round(item.I, 4, MidpointRounding.ToEven),
                ExplicitScoreNormalized: Math.Round(item.E, 4, MidpointRounding.ToEven),
                MatchPercentage: matchPct,
                AlgorithmCode: algCode,
                ModelName: modelName,
                ModelVersion: modelVersion,
                Status: RecommendationStatuses.Pending,
                Reason: item.Reason,
                RawExplicitScore: item.Candidate.RawExplicitScore));
        }

        return results;
    }

    public async Task<RecommendationBatchResult> GetOrGenerateRecommendationsAsync(
        Guid userId,
        Guid roleId,
        string? rawAlgorithm = "A3",
        bool forceRefresh = false,
        CancellationToken ct = default,
        Guid? experimentSessionId = null,
        string? dashboardCondition = null,
        bool isProfileFrozen = false,
        bool enforceControlledColdStart = false)
    {
        var normCondition = string.IsNullOrWhiteSpace(dashboardCondition)
            ? null
            : dashboardCondition.Trim().ToUpperInvariant();
        if (!TryNormalizeAlgorithm(rawAlgorithm, out var algCode, out var modelName, out var modelVersion))
        {
            throw new ArgumentException($"Thuật toán '{rawAlgorithm}' không hợp lệ.");
        }

        var permissions = await _db.WidgetRolePermissions
            .AsNoTracking()
            .Include(p => p.Widget)
            .Where(p => p.RoleId == roleId && p.IsAllowed && p.Widget.Status == WidgetStatuses.Active)
            .OrderBy(p => p.RolePriorityOrder)
            .ToListAsync(ct);

        if (permissions.Count == 0)
        {
            return new RecommendationBatchResult(
                BatchId: Guid.Empty,
                Mode: DashboardModes.D2RoleAndBehavior,
                AlgorithmCode: algCode,
                ModelName: modelName,
                ModelVersion: modelVersion,
                Recommendations: Array.Empty<ComputedWidgetRecommendation>());
        }

        var latestPrefUpdate = await _db.UserPreferences
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.RoleId == roleId)
            .Select(p => (DateTimeOffset?)p.UpdatedAt)
            .MaxAsync(ct);

        var latestInteractionTime = await _db.UserInteractions
            .AsNoTracking()
            .Where(i => i.UserId == userId && i.RoleId == roleId)
            .Select(i => (DateTimeOffset?)i.ReceivedAt)
            .MaxAsync(ct);

        var latestStateChange = latestPrefUpdate.HasValue && latestInteractionTime.HasValue
            ? (latestPrefUpdate.Value > latestInteractionTime.Value ? latestPrefUpdate.Value : latestInteractionTime.Value)
            : (latestPrefUpdate ?? latestInteractionTime);

        // Reuse existing PENDING batch if no new interactions/preferences occurred since it was generated.
        // Pre-Pilot Patch (GAP-P1-02): when inside an experiment condition (e.g. D2_OFF vs D2_ON),
        // NEVER reuse a PENDING batch from a different DashboardCondition — prevents cross-condition
        // batch bleeding across D2_OFF -> D2_ON while preserving out-of-session backfill (B5_02).
        if (!forceRefresh)
        {
            var latestBatchQuery = _db.Recommendations
                .AsNoTracking()
                .Where(r => r.UserId == userId &&
                            r.RoleId == roleId &&
                            r.ModelVersion == modelVersion &&
                            r.Status == RecommendationStatuses.Pending);

            if (experimentSessionId.HasValue)
            {
                latestBatchQuery = latestBatchQuery.Where(r =>
                    r.ExperimentSessionId == experimentSessionId.Value ||
                    r.ExperimentSessionId == null);
            }

            if (normCondition != null)
            {
                latestBatchQuery = latestBatchQuery.Where(r =>
                    r.DashboardCondition == normCondition ||
                    (r.ExperimentSessionId == null && r.DashboardCondition == null));
            }

            var latestBatchRow = await latestBatchQuery
                .OrderByDescending(r => r.CreatedAt)
                .FirstOrDefaultAsync(ct);

            if (latestBatchRow != null &&
                (isProfileFrozen || !latestStateChange.HasValue || latestBatchRow.CreatedAt >= latestStateChange.Value))
            {
                var existingBatchItems = await _db.Recommendations
                    .AsNoTracking()
                    .Include(r => r.Widget)
                    .Where(r => r.BatchId == latestBatchRow.BatchId && r.UserId == userId)
                    .OrderBy(r => r.Rank)
                    .ToListAsync(ct);

                if (existingBatchItems.Count > 0)
                {
                    // Phase 4.3B (Batch B5, ESC-05) + Pre-Pilot Patch (GAP-P1-02): backfill session
                    // and condition linkage on a reused out-of-session PENDING batch.
                    if (experimentSessionId.HasValue &&
                        existingBatchItems.Any(r => r.ExperimentSessionId == null || (normCondition != null && r.DashboardCondition == null)))
                    {
                        await _db.Recommendations
                            .Where(r => r.BatchId == latestBatchRow.BatchId && r.ExperimentSessionId == null)
                            .ExecuteUpdateAsync(s => s
                                .SetProperty(r => r.ExperimentSessionId, experimentSessionId.Value)
                                .SetProperty(r => r.DashboardCondition, r => r.DashboardCondition ?? normCondition), ct);

                        if (normCondition != null)
                        {
                            await _db.Recommendations
                                .Where(r => r.BatchId == latestBatchRow.BatchId && r.ExperimentSessionId == experimentSessionId.Value && r.DashboardCondition == null)
                                .ExecuteUpdateAsync(s => s.SetProperty(r => r.DashboardCondition, normCondition), ct);
                        }
                    }

                    var mappedExisting = existingBatchItems.Select(r =>
                    {
                        double rScore = 0.0, iScore = 0.0, eScore = 0.5;
                        double? rawExp = null;
                        int? storedMatchPct = null;
                        try
                        {
                            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(r.ContextMetadata) ? "{}" : r.ContextMetadata);
                            if (doc.RootElement.TryGetProperty("roleScore", out var rs) && rs.ValueKind == JsonValueKind.Number) rScore = rs.GetDouble();
                            if (doc.RootElement.TryGetProperty("implicitScore", out var ims) && ims.ValueKind == JsonValueKind.Number) iScore = ims.GetDouble();
                            if (doc.RootElement.TryGetProperty("explicitScore", out var exs) && exs.ValueKind == JsonValueKind.Number) eScore = exs.GetDouble();
                            if (doc.RootElement.TryGetProperty("rawExplicitScore", out var rawEx) && rawEx.ValueKind == JsonValueKind.Number) rawExp = rawEx.GetDouble();
                            if (doc.RootElement.TryGetProperty("matchPercentage", out var mp) && mp.ValueKind == JsonValueKind.Number) storedMatchPct = mp.GetInt32();
                        }
                        catch
                        {
                            // Ignore malformed metadata
                        }

                        // Phase 4.4 (QD-3b / W3-1 fix): read ContextMetadata.matchPercentage first;
                        // fallback to identical ComputeMatchIndex(RoundToEven(r.Score, 4)) with NO 50% floor.
                        double storedScore = Math.Round(r.Score, 4, MidpointRounding.ToEven);
                        int matchPct = storedMatchPct ?? ComputeMatchIndex(storedScore);
                        return new ComputedWidgetRecommendation(
                            RecommendationId: r.Id,
                            BatchId: r.BatchId,
                            WidgetId: r.WidgetId,
                            WidgetCode: r.Widget?.Code ?? "W_UNKNOWN",
                            WidgetTitle: r.Widget?.Name ?? string.Empty,
                            WidgetCategory: (r.Widget?.Category ?? "ACADEMIC").ToUpperInvariant(),
                            Rank: r.Rank,
                            Score: storedScore,
                            RoleScore: rScore,
                            ImplicitScoreNormalized: iScore,
                            ExplicitScoreNormalized: eScore,
                            MatchPercentage: matchPct,
                            AlgorithmCode: algCode,
                            ModelName: r.ModelName,
                            ModelVersion: r.ModelVersion,
                            Status: r.Status,
                            Reason: r.RecommendationReason ?? string.Empty,
                            RawExplicitScore: rawExp);
                    }).ToList();

                    return new RecommendationBatchResult(
                        BatchId: latestBatchRow.BatchId,
                        Mode: DashboardModes.D2RoleAndBehavior,
                        AlgorithmCode: algCode,
                        ModelName: modelName,
                        ModelVersion: modelVersion,
                        Recommendations: mappedExisting);
                }
            }
        }

        // Load user preferences for this role
        var preferences = await _db.UserPreferences
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.RoleId == roleId)
            .ToDictionaryAsync(p => p.WidgetId, ct);

        // Load user interaction counts per widget
        var userInteractionStats = await _db.UserInteractions
            .AsNoTracking()
            .Where(i => i.UserId == userId && i.RoleId == roleId && i.WidgetId.HasValue)
            .GroupBy(i => i.WidgetId!.Value)
            .Select(g => new
            {
                WidgetId = g.Key,
                TotalCount = g.Count(),
                FilterCount = g.Count(x => x.ActionType == InteractionActionTypes.Filter),
                LatestAt = g.Max(x => (DateTimeOffset?)x.OccurredAt)
            })
            .ToDictionaryAsync(x => x.WidgetId, ct);

        // Load role-wide interaction counts for Popularity algorithm.
        // Phase 4.3B (Batch B8, ESC-08): the popularity signal must be CLEAN — meta-UI events
        // (shared source list: InteractionsController.IsMetaUiAction) and LIKE/DISLIKE explicit
        // feedback are excluded. Filtered in memory so the meta-UI definition stays a single
        // source of truth (no SQL duplication that could drift).
        var roleWideRows = await _db.UserInteractions
            .AsNoTracking()
            .Where(i => i.RoleId == roleId && i.WidgetId.HasValue)
            .Select(i => new { i.WidgetId, i.ActionType, i.Metadata })
            .ToListAsync(ct);

        var roleGlobalCounts = roleWideRows
            .Where(i => i.WidgetId.HasValue &&
                        i.ActionType != InteractionActionTypes.Like &&
                        i.ActionType != InteractionActionTypes.Dislike &&
                        !InteractionsController.IsMetaUiAction(i.Metadata))
            .GroupBy(i => i.WidgetId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var candidates = permissions.Select(perm =>
        {
            preferences.TryGetValue(perm.WidgetId, out var pref);
            userInteractionStats.TryGetValue(perm.WidgetId, out var uStat);
            roleGlobalCounts.TryGetValue(perm.WidgetId, out var globalCount);

            var lastInteracted = pref?.LastInteractedAt ?? uStat?.LatestAt;

            return new WidgetRankingCandidate(
                WidgetId: perm.WidgetId,
                WidgetCode: perm.Widget.Code,
                WidgetName: perm.Widget.Name,
                Category: perm.Widget.Category,
                RolePriorityOrder: perm.RolePriorityOrder,
                IsMandatoryForRole: perm.IsMandatoryForRole,
                RawImplicitScore: pref?.ImplicitScore ?? 0.0,
                RawExplicitScore: pref?.ExplicitScore,
                ViewCount: pref?.ViewCount ?? 0,
                MeaningfulInteractionCount: pref?.MeaningfulInteractionCount ?? (uStat?.TotalCount ?? 0),
                FilterInteractionCount: uStat?.FilterCount ?? 0,
                RoleGlobalInteractionCount: globalCount,
                LastInteractedAt: lastInteracted);
        }).ToList();

        // Phase 1.5 + Phase 4.4 (QD3-07): Cold-Start Safety Rule.
        // In controlled sessions (enforceControlledColdStart == true), forceRefresh CANNOT bypass cold-start guard.
        bool isBehaviorAdaptiveAlg = algCode is "A1" or "A2" or "A3" or "RECENCY_AWARE";
        if ((!forceRefresh || enforceControlledColdStart) && isBehaviorAdaptiveAlg && IsColdStartUser(candidates))
        {
            return new RecommendationBatchResult(
                BatchId: Guid.Empty,
                Mode: DashboardModes.D2RoleAndBehavior,
                AlgorithmCode: algCode,
                ModelName: modelName,
                ModelVersion: modelVersion,
                Recommendations: Array.Empty<ComputedWidgetRecommendation>(),
                IsColdStart: true);
        }

        var newBatchId = Guid.NewGuid();
        var nowUtc = DateTimeOffset.UtcNow;
        var computedList = ComputeRankedWidgets(candidates, algCode, newBatchId, nowUtc);

        // Mark older PENDING rows for this user + role + modelVersion as IGNORED to keep history clean
        var stalePending = await _db.Recommendations
            .Where(r => r.UserId == userId &&
                        r.RoleId == roleId &&
                        r.ModelVersion == modelVersion &&
                        r.Status == RecommendationStatuses.Pending)
            .ToListAsync(ct);

        foreach (var stale in stalePending)
        {
            stale.Status = RecommendationStatuses.Ignored;
            stale.RespondedAt = nowUtc;
        }

        // Persist the new recommendation batch to PostgreSQL
        var entitiesToInsert = computedList.Select(item => new Recommendation
        {
            Id = item.RecommendationId,
            BatchId = newBatchId,
            UserId = userId,
            RoleId = roleId,
            WidgetId = item.WidgetId,
            ExperimentSessionId = experimentSessionId,
            DashboardCondition = normCondition,
            Score = item.Score,
            Rank = item.Rank,
            ModelName = item.ModelName,
            ModelVersion = item.ModelVersion,
            RecommendationReason = item.Reason,
            Status = RecommendationStatuses.Pending,
            ContextMetadata = JsonSerializer.Serialize(new
            {
                algorithm = item.AlgorithmCode,
                dashboardCondition = normCondition,
                weightsVersion = DefaultWeightsVersion,
                roleScore = item.RoleScore,
                implicitScore = item.ImplicitScoreNormalized,
                explicitScore = item.ExplicitScoreNormalized,
                rawExplicitScore = item.RawExplicitScore,
                matchPercentage = item.MatchPercentage
            }),
            CreatedAt = nowUtc
        }).ToList();

        _db.Recommendations.AddRange(entitiesToInsert);
        await _db.SaveChangesAsync(ct);

        return new RecommendationBatchResult(
            BatchId: newBatchId,
            Mode: DashboardModes.D2RoleAndBehavior,
            AlgorithmCode: algCode,
            ModelName: modelName,
            ModelVersion: modelVersion,
            Recommendations: computedList);
    }
}
