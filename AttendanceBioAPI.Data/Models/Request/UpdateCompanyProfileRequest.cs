using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Data.Models.Request
{
    public class UpdateCompanyProfileRequest
    {
        public string? CompanyName { get; set; }
        public string? CompanyAddress1 { get; set; }
        public string? CompanyCity { get; set; }
        public string? CompanyState { get; set; }
        public string? CompanyCountry { get; set; }
        public string? FedTaxID { get; set; }
        public string? CompanyEmail { get; set; }
        public string? CompanyPhone { get; set; }
        public string? CompanyWebAddress { get; set; }
        public string? CompanyLogoUrl { get; set; }
        public string? CompanyLogoFilename { get; set; }
        public string? CurrencyID { get; set; }
    }
}
