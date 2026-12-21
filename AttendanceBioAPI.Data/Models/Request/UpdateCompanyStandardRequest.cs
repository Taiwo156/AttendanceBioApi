namespace AttendanceBioAPI.Data.Models.Requests;

public class UpdateCompanyStandardRequest
{
    public int? TaxFiscalYear { get; set; }
    public DateTime? CurrentPeriod { get; set; }
    public bool? Prorate { get; set; }
    public string? PorationBasis { get; set; }
    public bool? GrossUpNonStatutoryforTax { get; set; }

    public string? ResumptionTime { get; set; }
    public string? GraceTime { get; set; }
    public double? WorkingHrs { get; set; }
    public double? WorkingDays { get; set; }

    public bool? BioSaturday { get; set; }
    public bool? BioSunday { get; set; }
    public int? NoofLatenessAsAbsent { get; set; }
    public bool? LeaveDaysWithWeekends { get; set; }
    public bool? AutoPromotion { get; set; }
    public int? EmployeeProbationPeriod { get; set; }
}