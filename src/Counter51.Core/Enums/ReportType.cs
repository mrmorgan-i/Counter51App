namespace Counter51.Core.Enums;

/// <summary>
/// COUNTER 5.1 Master Report Types
/// </summary>
public enum ReportType
{
    // Platform Report - Summary of activity across platforms
    PR,
    // Database Report - Activity by database
    DR,
    // Title Report - Activity by title (journal, book)
    TR,
    // Item Report - Granular activity by item (article, chapter)
    IR
}

// COUNTER 5.1 Standard Views of Reports
public enum StandardView
{
    // Platform Views
    PR_P1,      // Platform Usage

    // Database Views
    DR_D1,      // Database Search and Item Usage
    DR_D2,      // Database Access Denied

    // Title Views
    TR_B1,      // Book Requests (Controlled)
    TR_B2,      // Book Access Denied
    TR_B3,      // Book Usage by Access Type
    TR_J1,      // Journal Requests (Controlled)
    TR_J2,      // Journal Access Denied
    TR_J3,      // Journal Usage by Access Type
    TR_J4,      // Journal Requests by YOP

    // Item Views
    IR_A1,      // Journal Article Requests
    IR_M1       // Multimedia Item Requests
}

