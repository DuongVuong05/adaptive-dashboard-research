using System.Security.Cryptography;
using System.Text;
using AdaptiveDashboard.Backend.Data;
using AdaptiveDashboard.Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace AdaptiveDashboard.Backend.Services;

/// <summary>
/// Phase 4.2B (Batch C): Server-side experiment protocol controller implementing:
/// - DEC-04: Full 6 permutations of (D0, D1, D2) with block-balanced server assignment per (RoleId, ExperimentPhase).
/// - DEC-05: Within-subjects D2-OFF / D2-ON counterbalancing (6 permutations x 2 explanation orders = 12 balanced blocks).
/// - Sequential condition progression & D2 Learning -> Evaluation (Profile Freeze) state helpers.
/// </summary>
public static class ExperimentControlService
{
    public sealed record BalancedBlockDefinition(
        int BlockIndex,
        string BasePermutation,
        string D2ExplanationOrder,
        string ConditionOrder,
        string FirstCondition);

    /// <summary>
    /// All 12 balanced within-subjects counterbalancing blocks:
    /// 6 full permutations of (D0, D1, D2) x 2 D2 explanation orders (OFF_FIRST, ON_FIRST).
    /// </summary>
    public static readonly IReadOnlyList<BalancedBlockDefinition> AllBalancedBlocks =
    [
        // ĐỢT A (A7): xen kẽ từng cặp OFF_FIRST / ON_FIRST cho từng hoán vị cơ sở để
        // với cỡ mẫu nhỏ (Pilot N = 6..8) đã cân bằng 3–4 OFF_FIRST và 3–4 ON_FIRST,
        // đồng thời vẫn phủ đủ 12/12 block khi N = 12, 24, 36 (6 hoán vị × 2 thứ tự).
        new(0,  "D0->D1->D2", D2ExplanationOrders.OffFirst, "D0->D1->D2_OFF->D2_ON", ExperimentConditions.D0),
        new(1,  "D0->D1->D2", D2ExplanationOrders.OnFirst,  "D0->D1->D2_ON->D2_OFF", ExperimentConditions.D0),
        new(2,  "D0->D2->D1", D2ExplanationOrders.OffFirst, "D0->D2_OFF->D2_ON->D1", ExperimentConditions.D0),
        new(3,  "D0->D2->D1", D2ExplanationOrders.OnFirst,  "D0->D2_ON->D2_OFF->D1", ExperimentConditions.D0),
        new(4,  "D1->D0->D2", D2ExplanationOrders.OffFirst, "D1->D0->D2_OFF->D2_ON", ExperimentConditions.D1),
        new(5,  "D1->D0->D2", D2ExplanationOrders.OnFirst,  "D1->D0->D2_ON->D2_OFF", ExperimentConditions.D1),
        new(6,  "D1->D2->D0", D2ExplanationOrders.OffFirst, "D1->D2_OFF->D2_ON->D0", ExperimentConditions.D1),
        new(7,  "D1->D2->D0", D2ExplanationOrders.OnFirst,  "D1->D2_ON->D2_OFF->D0", ExperimentConditions.D1),
        new(8,  "D2->D0->D1", D2ExplanationOrders.OffFirst, "D2_OFF->D2_ON->D0->D1", ExperimentConditions.D2Off),
        new(9,  "D2->D0->D1", D2ExplanationOrders.OnFirst,  "D2_ON->D2_OFF->D0->D1", ExperimentConditions.D2On),
        new(10, "D2->D1->D0", D2ExplanationOrders.OffFirst, "D2_OFF->D2_ON->D1->D0", ExperimentConditions.D2Off),
        new(11, "D2->D1->D0", D2ExplanationOrders.OnFirst,  "D2_ON->D2_OFF->D1->D0", ExperimentConditions.D2On),
    ];

    public static bool IsD2Condition(string? condition)
    {
        var norm = (condition ?? string.Empty).Trim().ToUpperInvariant();
        return norm is ExperimentConditions.D2 or ExperimentConditions.D2Off or ExperimentConditions.D2On;
    }

    public static string ToLayoutDashboardMode(string? condition)
    {
        var norm = (condition ?? string.Empty).Trim().ToUpperInvariant();
        return norm switch
        {
            ExperimentConditions.D0 => DashboardModes.D0Fixed,
            ExperimentConditions.D1 => DashboardModes.D1RoleBased,
            _ => DashboardModes.D2RoleAndBehavior
        };
    }

    public static bool ResolveShowExplanationsForCondition(string? condition, bool fallbackSessionFlag)
    {
        var norm = (condition ?? string.Empty).Trim().ToUpperInvariant();
        return norm switch
        {
            ExperimentConditions.D2Off => false,
            ExperimentConditions.D2On => true,
            _ => fallbackSessionFlag
        };
    }

    /// <summary>
    /// Parses ConditionOrder into a validated sequence of conditions.
    /// Supports both:
    /// - Controlled 4-condition within-subjects sequence: D0, D1, D2_OFF, D2_ON (DEC-04 + DEC-05).
    /// - Legacy 3-condition sequence: D0, D1, D2 (backward compatibility).
    /// Rejects null/empty, duplicates, unknown tokens, or incomplete sets.
    /// </summary>
    public static bool TryParseConditionSequence(
        string? conditionOrder,
        out IReadOnlyList<string> sequence,
        out bool isFourConditionWithinSubjects,
        out string? errorMessage)
    {
        sequence = Array.Empty<string>();
        isFourConditionWithinSubjects = false;
        errorMessage = null;

        if (string.IsNullOrWhiteSpace(conditionOrder))
        {
            errorMessage = "Phiên thực nghiệm thiếu cấu hình ConditionOrder hợp lệ.";
            return false;
        }

        var tokens = conditionOrder
            .Split(["->", ",", ";", " ", "\t"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.ToUpperInvariant())
            .ToList();

        if (tokens.Count == 4 &&
            tokens.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 4 &&
            ExperimentConditions.WithinSubjectsFour.All(req => tokens.Contains(req, StringComparer.OrdinalIgnoreCase)))
        {
            sequence = tokens;
            isFourConditionWithinSubjects = true;
            return true;
        }

        if (tokens.Count == 3 &&
            tokens.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 3 &&
            ExperimentConditions.LegacyThree.All(req => tokens.Contains(req, StringComparer.OrdinalIgnoreCase)))
        {
            sequence = tokens;
            isFourConditionWithinSubjects = false;
            return true;
        }

        errorMessage =
            $"ConditionOrder '{conditionOrder}' không hợp lệ: bắt buộc chứa đúng 3 điều kiện (D0, D1, D2) hoặc 4 điều kiện (D0, D1, D2_OFF, D2_ON) không trùng lặp.";
        return false;
    }

    public static string? GetNextCondition(string? conditionOrder, string? currentCondition)
    {
        if (!TryParseConditionSequence(conditionOrder, out var seq, out _, out _))
        {
            return null;
        }

        var norm = (currentCondition ?? string.Empty).Trim().ToUpperInvariant();
        for (int i = 0; i < seq.Count - 1; i++)
        {
            if (string.Equals(seq[i], norm, StringComparison.OrdinalIgnoreCase))
            {
                return seq[i + 1];
            }
        }

        return null;
    }

    /// <summary>
    /// Assigns the next least-used block among the 12 balanced blocks for the given (RoleId, ExperimentPhase),
    /// serialized using a PostgreSQL transaction-scoped advisory lock (pg_advisory_xact_lock) so concurrent
    /// StartSession calls never pick duplicate blocks prematurely.
    /// Caller MUST have an active transaction on relational PostgreSQL (or this method runs safely inside one).
    /// </summary>
    public static async Task<BalancedBlockDefinition> AssignNextBalancedBlockAsync(
        ApplicationDbContext db,
        Guid roleId,
        string experimentPhase,
        CancellationToken ct)
    {
        var normPhase = string.Equals(experimentPhase, ExperimentPhases.Pilot, StringComparison.OrdinalIgnoreCase)
            ? ExperimentPhases.Pilot
            : ExperimentPhases.Main;

        if (db.Database.IsRelational())
        {
            long lockKey = ComputeAdvisoryLockKey(roleId, normPhase);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({lockKey})",
                ct);
        }

        var validOrders = AllBalancedBlocks.Select(b => b.ConditionOrder).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existingCounts = await db.ExperimentSessions
            .AsNoTracking()
            .Where(s => s.RoleId == roleId &&
                        s.ExperimentPhase == normPhase &&
                        s.Status != ExperimentSessionStatuses.Aborted &&
                        validOrders.Contains(s.ConditionOrder))
            .GroupBy(s => s.ConditionOrder)
            .Select(g => new { ConditionOrder = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var countMap = existingCounts.ToDictionary(x => x.ConditionOrder, x => x.Count, StringComparer.OrdinalIgnoreCase);

        BalancedBlockDefinition selected = AllBalancedBlocks[0];
        int minCount = int.MaxValue;

        foreach (var block in AllBalancedBlocks)
        {
            int c = countMap.TryGetValue(block.ConditionOrder, out var val) ? val : 0;
            if (c < minCount)
            {
                minCount = c;
                selected = block;
            }
        }

        return selected;
    }

    private static long ComputeAdvisoryLockKey(Guid roleId, string phase)
    {
        var raw = Encoding.UTF8.GetBytes($"AdaptiveDashboard:BlockAssign:{roleId:N}:{phase.ToUpperInvariant()}");
        var hash = SHA256.HashData(raw);
        return BitConverter.ToInt64(hash, 0);
    }
}
