using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Data.Models
{
    public class CompanyStandard
    {
        public string CompanyId { get; set; } = string.Empty;
        public string DivisionId { get; set; } = string.Empty;
        public string DepartmentId { get; set; } = string.Empty;
        public string CompanyStdId { get; set; } = string.Empty;

        public int? TaxFiscalYear { get; set; }
        public DateTime? CurrentPeriod { get; set; }
        public bool? Prorate { get; set; }
        public string? PorationBasis { get; set; }
        public bool? GrossUpNonStatutoryforTax { get; set; }

        public DateTime? ResumptionTime { get; set; }
        public DateTime? GraceTime { get; set; }
        public double? WorkingHrs { get; set; }
        public double? WorkingDays { get; set; }

        public bool? BioSaturday { get; set; }
        public bool? BioSunday { get; set; }
        public int? NoofLatenessAsAbsent { get; set; }
        public bool? LeaveDaysWithWeekends { get; set; }
        public bool? AutoPromotion { get; set; }
        public int? EmployeeProbationPeriod { get; set; }
    }
}
