using ClosedXML.Excel;
using WorkforceRoster.Api.DTOs;

namespace WorkforceRoster.Api.Services;

public interface IRosterExcelExportService
{
    Task<(byte[] Content, string FileName)> ExportPeriodAsync(Guid periodId, CancellationToken ct = default);
}

public sealed class RosterExcelExportService : IRosterExcelExportService
{
    private readonly IRosterService _rosterService;

    public RosterExcelExportService(IRosterService rosterService)
    {
        _rosterService = rosterService;
    }

    public async Task<(byte[] Content, string FileName)> ExportPeriodAsync(Guid periodId, CancellationToken ct = default)
    {
        var matrix = await _rosterService.GetMatrixAsync(periodId, ct);

        var dates = new List<DateOnly>();
        for (var d = matrix.Period.StartDate; d <= matrix.Period.EndDate; d = d.AddDays(1))
            dates.Add(d);

        var assignmentMap = matrix.Assignments.ToDictionary(a => (a.NurseId, a.Date), a => a);
        var leaveSet = new HashSet<(Guid, DateOnly)>();
        foreach (var l in matrix.ApprovedLeaves)
        {
            for (var d = l.StartDate; d <= l.EndDate; d = d.AddDays(1))
                leaveSet.Add((l.NurseId, d));
        }

        var coverageMap = matrix.Coverage.ToDictionary(c => (c.Date, c.ShiftCode), c => c);

        using var wb = new XLWorkbook();

        // ===== SHEET 1: Roster Matrix =====
        var ws = wb.Worksheets.Add("Roster Matrix");
        ws.Cell(1, 1).Value = $"{matrix.Period.Name} ({matrix.Period.StartDate:yyyy-MM-dd} to {matrix.Period.EndDate:yyyy-MM-dd})";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;

        ws.Cell(2, 1).Value = "Shifts: DAY (07:00-15:00), EVE (15:00-23:00), NGT (23:00-07:00) | ★ = 10+y Shift Lead | LV = Approved Leave | Orange = Admin Overruled";
        ws.Cell(2, 1).Style.Font.FontSize = 10;
        ws.Cell(2, 1).Style.Font.FontColor = XLColor.DarkSlateGray;

        const int headerRow = 4;
        string[] fixedHeaders = ["Code", "Full Name", "Department", "Position", "Role", "Hire Date", "Exp (Yrs)", "Tier"];
        for (var i = 0; i < fixedHeaders.Length; i++)
        {
            var cell = ws.Cell(headerRow, i + 1);
            cell.Value = fixedHeaders[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1e293b");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        var dateStartCol = fixedHeaders.Length + 1;
        for (var i = 0; i < dates.Count; i++)
        {
            var d = dates[i];
            var col = dateStartCol + i;
            var cell = ws.Cell(headerRow, col);
            cell.Value = $"{d:dd}\n{d:ddd}";
            cell.Style.Alignment.WrapText = true;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Font.Bold = true;
            var isWeekend = d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            cell.Style.Fill.BackgroundColor = isWeekend ? XLColor.FromHtml("#fef3c7") : XLColor.FromHtml("#e2e8f0");
            cell.Style.Font.FontColor = isWeekend ? XLColor.FromHtml("#92400e") : XLColor.FromHtml("#1e293b");
            ws.Column(col).Width = 7.5;
        }

        var row = headerRow + 1;
        var orderedNurses = matrix.Nurses
            .OrderBy(n => n.IsShiftEligible ? 1 : 0)
            .ThenBy(n => n.Role)
            .ThenByDescending(n => n.YearsOfExperience)
            .ThenBy(n => n.EmployeeCode)
            .ToList();

        foreach (var nurse in orderedNurses)
        {
            ws.Cell(row, 1).Value = nurse.EmployeeCode;
            ws.Cell(row, 2).Value = nurse.FullName;
            ws.Cell(row, 3).Value = nurse.Department;
            ws.Cell(row, 4).Value = nurse.Position;
            ws.Cell(row, 5).Value = nurse.IsShiftEligible ? nurse.Role : $"{nurse.Role} (Admin)";
            ws.Cell(row, 6).Value = nurse.HireDate.ToString("yyyy-MM-dd");
            ws.Cell(row, 7).Value = nurse.YearsOfExperience;
            ws.Cell(row, 8).Value = FormatTierLabel(nurse.ExperienceTier);

            if (!nurse.IsShiftEligible)
            {
                ws.Range(row, 1, row, dateStartCol + dates.Count - 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#eef2ff");
            }

            for (var i = 0; i < dates.Count; i++)
            {
                var d = dates[i];
                var col = dateStartCol + i;
                var cell = ws.Cell(row, col);
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                if (!nurse.IsShiftEligible)
                {
                    var isWeekend = d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
                    cell.Value = isWeekend ? "OFF" : "ADMIN";
                    cell.Style.Font.FontColor = isWeekend ? XLColor.Gray : XLColor.FromHtml("#3730a3");
                    continue;
                }

                if (assignmentMap.TryGetValue((nurse.Id, d), out var assign))
                {
                    cell.Value = assign.IsShiftLead ? $"★{assign.ShiftCode}" : assign.ShiftCode;
                    cell.Style.Font.Bold = true;

                    if (assign.IsOverruled)
                    {
                        cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#fed7aa");
                        cell.Style.Font.FontColor = XLColor.FromHtml("#9a3412");
                    }
                    else
                    {
                        switch (assign.ShiftCode)
                        {
                            case "DAY":
                                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#dbeafe");
                                cell.Style.Font.FontColor = XLColor.FromHtml("#1e40af");
                                break;
                            case "EVE":
                                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#ede9fe");
                                cell.Style.Font.FontColor = XLColor.FromHtml("#5b21b6");
                                break;
                            case "NGT":
                                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1e293b");
                                cell.Style.Font.FontColor = XLColor.White;
                                break;
                        }
                    }
                }
                else if (leaveSet.Contains((nurse.Id, d)))
                {
                    cell.Value = "LV";
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#ffe4e6");
                    cell.Style.Font.FontColor = XLColor.FromHtml("#be123c");
                    cell.Style.Font.Bold = true;
                }
                else
                {
                    cell.Value = "-";
                    cell.Style.Font.FontColor = XLColor.LightGray;
                }
            }

            row++;
        }

        // Coverage Footer
        row++;
        foreach (var st in matrix.ShiftTypes)
        {
            ws.Cell(row, 1).Value = $"Coverage {st.Code}";
            ws.Cell(row, 2).Value = "Lead / RN / NA";
            ws.Range(row, 1, row, fixedHeaders.Length).Style.Font.Bold = true;
            ws.Range(row, 1, row, fixedHeaders.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#f1f5f9");

            for (var i = 0; i < dates.Count; i++)
            {
                var d = dates[i];
                var col = dateStartCol + i;
                var cell = ws.Cell(row, col);
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cell.Style.Font.FontSize = 9;

                if (coverageMap.TryGetValue((d, st.Code), out var cov))
                {
                    cell.Value = $"{cov.ShiftLeadAssigned}/{cov.ShiftLeadRequired} {cov.RnAssigned}/{cov.RnRequired} {cov.NaAssigned}/{cov.NaRequired}";
                    var ok = cov.ShiftLeadAssigned >= cov.ShiftLeadRequired &&
                             cov.RnAssigned == cov.RnRequired &&
                             cov.NaAssigned == cov.NaRequired;
                    cell.Style.Fill.BackgroundColor = ok ? XLColor.FromHtml("#dcfce7") : XLColor.FromHtml("#fee2e2");
                    cell.Style.Font.FontColor = ok ? XLColor.FromHtml("#166534") : XLColor.FromHtml("#991b1b");
                }
            }
            row++;
        }

        ws.Range(headerRow, 1, row - 1, dateStartCol + dates.Count - 1).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        ws.Range(headerRow, 1, row - 1, dateStartCol + dates.Count - 1).Style.Border.InsideBorder = XLBorderStyleValues.Hair;
        ws.SheetView.Freeze(headerRow, 2);
        for (var c = 1; c <= fixedHeaders.Length; c++)
            ws.Column(c).AdjustToContents();

        // ===== SHEET 2: Summary & Audit =====
        var summaryWs = wb.Worksheets.Add("Summary");
        string[] sumHeaders = ["Code", "Full Name", "Department", "Position", "Role", "Hire Date", "Exp (Yrs)", "Tier", "DAY", "EVE", "NGT", "Total Shifts", "Total Hours", "Lead Shifts"];
        for (var i = 0; i < sumHeaders.Length; i++)
        {
            var c = summaryWs.Cell(1, i + 1);
            c.Value = sumHeaders[i];
            c.Style.Font.Bold = true;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml("#1e293b");
            c.Style.Font.FontColor = XLColor.White;
        }

        var shiftHours = matrix.ShiftTypes.ToDictionary(s => s.Id, s => s.DurationHours);
        var sRow = 2;
        foreach (var nurse in orderedNurses)
        {
            var mine = matrix.Assignments.Where(a => a.NurseId == nurse.Id).ToList();
            var dayCount = mine.Count(a => a.ShiftCode == "DAY");
            var eveCount = mine.Count(a => a.ShiftCode == "EVE");
            var ngtCount = mine.Count(a => a.ShiftCode == "NGT");
            var totalHours = mine.Sum(a => shiftHours.GetValueOrDefault(a.ShiftTypeId, 8));
            var leadCount = mine.Count(a => a.IsShiftLead);

            summaryWs.Cell(sRow, 1).Value = nurse.EmployeeCode;
            summaryWs.Cell(sRow, 2).Value = nurse.FullName;
            summaryWs.Cell(sRow, 3).Value = nurse.Department;
            summaryWs.Cell(sRow, 4).Value = nurse.Position;
            summaryWs.Cell(sRow, 5).Value = nurse.Role;
            summaryWs.Cell(sRow, 6).Value = nurse.HireDate.ToString("yyyy-MM-dd");
            summaryWs.Cell(sRow, 7).Value = nurse.YearsOfExperience;
            summaryWs.Cell(sRow, 8).Value = FormatTierLabel(nurse.ExperienceTier);
            summaryWs.Cell(sRow, 9).Value = dayCount;
            summaryWs.Cell(sRow, 10).Value = eveCount;
            summaryWs.Cell(sRow, 11).Value = ngtCount;
            summaryWs.Cell(sRow, 12).Value = mine.Count;
            summaryWs.Cell(sRow, 13).Value = totalHours;
            summaryWs.Cell(sRow, 14).Value = leadCount;
            sRow++;
        }

        summaryWs.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        var fileName = $"roster-{matrix.Period.Year}-{matrix.Period.Month:00}.xlsx";
        return (ms.ToArray(), fileName);
    }

    private static string FormatTierLabel(string tier) => tier switch
    {
        "TenPlusYears" => "10+ yrs",
        "FiveToTenYears" => "5-10 yrs",
        "ThreeToFourYears" => "3-4 yrs",
        "ZeroToTwoYears" => "0-2 yrs",
        _ => "-"
    };
}
