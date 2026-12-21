using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Service.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Service
{
    public class DesignationService : IDesignationService
    {
        private readonly IDesignationRepository _repository;
        private readonly ICurrentUserService _currentUserService;

        public DesignationService(
            IDesignationRepository repository,
            ICurrentUserService currentUserService)
        {
            _repository = repository;
            _currentUserService = currentUserService;
        }

        public Task<IEnumerable<Designation>> GetAllAsync()
        {
            return _repository.GetAllAsync(
                _currentUserService.CompanyId,
                _currentUserService.DivisionId,
                _currentUserService.DepartmentId);
        }
    }
}
