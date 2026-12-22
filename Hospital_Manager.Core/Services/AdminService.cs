using Data_Hospital_Manager;
using Data_Hospital_Manager.Entities;
using Hospital_Manager.Core.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hospital_Manager.Core.Services
{
    public class AdminService : IAdminService
    {
        private readonly HospitalDbContext _context;
        private readonly UserManager<User> _userManager;
        public AdminService(HospitalDbContext context, UserManager<User> userManager)
        {
            _context = context;
            _userManager = userManager;
        }
        public async Task<IEnumerable<Doctor>> GetPendingDoctorsAsync()
        {
            return await _context.Doctors.Include(d => d.Hospital).Include(d => d.User).Where(d => !d.IsAccepted).ToListAsync();
        }
        public async Task<Doctor?> AcceptDoctorAsync(int id)
        {
            var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.Id == id && !d.IsAccepted);
            if (doctor == null) return null;
            doctor.IsAccepted = true;
            await _context.SaveChangesAsync();
            return doctor;
        }
        public async Task<Doctor?> RejectDoctorAsync(int id)
        {
            var doctor = await _context.Doctors.Include(d => d.User).FirstOrDefaultAsync(d => d.Id == id && !d.IsAccepted);
            if (doctor == null) return null;
            await using var transaction = await _context.Database.BeginTransactionAsync();
            var user = doctor.User;
            _context.Doctors.Remove(doctor);
            await _context.SaveChangesAsync();
            if (user != null)
            {
                var result = await _userManager.DeleteAsync(user);
                if (!result.Succeeded) throw new Exception("User deletion failed.");
            }
            await transaction.CommitAsync();
            return doctor;
        }
    }
}
