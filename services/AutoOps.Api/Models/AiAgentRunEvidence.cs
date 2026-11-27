
using System;

namespace AutoOps.Api.Models;

// ========================================
// EVIDENCE USED BY AN AI AGENT
// ========================================

public class AiAgentRunEvidence
{
    // The AI execution
    public Guid AiAgentRunId { get; set; }

    public AiAgentRun AiAgentRun { get; set; }
        = null!;

    // The inspection photograph
    public Guid InspectionImageId { get; set; }

    public InspectionImage InspectionImage { get; set; }
        = null!;

    // When the photograph was linked to the run
    public DateTime LinkedAtUtc { get; set; }
        = DateTime.UtcNow;
}
