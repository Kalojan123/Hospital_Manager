using Data_Hospital_Manager;
using Data_Hospital_Manager.Entities;
using Hospital_Manager.Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Client;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Hospital_Manager.Core.Services
{
    public class DoctorService : IDoctorService
    {
        private readonly HospitalDbContext context_new;
        public DoctorService(HospitalDbContext context)
        {
            context_new = context;
        }
        public async Task<List<Doctor>> GetAllDoctorsAsync(string? search, string? specialty, string? sortOrder)
        {
            var query = context_new.Doctors.Include(d => d.Hospital).Where(d => d.IsAccepted && !d.Hospital.IsDeleted);
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(d => d.FirstName.Contains(search) || d.LastName.Contains(search));
            }
            if (!string.IsNullOrWhiteSpace(specialty))
            {
                query = query.Where(d => d.Specialty.Contains(specialty));
            }
            switch (sortOrder) 
            {
                case "name_asc":
                    query = query.OrderBy(d => d.FirstName).ThenBy(d => d.LastName);
                    break;
                case "name_desc":
                    query = query.OrderByDescending(d => d.FirstName).ThenByDescending(d => d.LastName);
                    break;
                case "specialty":
                    query = query.OrderBy(d => d.Specialty).ThenBy(d => d.FirstName);
                    break;
                default:
                    query = query.OrderBy(d => d.FirstName).ThenBy(d => d.LastName);
                    break;
            }
            return await query.ToListAsync();

        }
        public async Task<Doctor?> GetDoctorByIdAsync(int id)
        {
            return await context_new.Doctors.FindAsync(id);
        }
        public async Task<Doctor?> GetDoctorDetailsAsync(int id)
        {
            return await context_new.Doctors.Include(d => d.Hospital).Include(d => d.DoctorPatients).ThenInclude(d => d.Patient).FirstOrDefaultAsync(d => d.Id == id && d.IsAccepted);
        }
        public async Task AddDoctorAsync(Doctor doctor)
        {
            context_new.Doctors.Add(doctor);
            await context_new.SaveChangesAsync();
        }
        public async Task UpdateDoctorAsync(Doctor doctor)
        {
            await context_new.SaveChangesAsync();
        }
        public async Task DeleteDoctorAsync(int id)
        {
            var doctor = await context_new.Doctors.Include(d => d.DoctorPatients).FirstOrDefaultAsync(d => d.Id == id);
            if (doctor != null)
            {
                context_new.DoctorPatients.RemoveRange(doctor.DoctorPatients);
                context_new.Doctors.Remove(doctor);
                await context_new.SaveChangesAsync();
            }
        }
        public async Task<Doctor?> GetDoctorByUserAsync(Guid userId)
        {
            return await context_new.Doctors.FirstOrDefaultAsync(d => d.UserId == userId);
        }
        public async Task<Doctor?> GetDoctorByUserIdAsync(Guid UserId)
        {
            return await context_new.Doctors.FirstOrDefaultAsync(d => d.UserId == UserId);
        }
    }
}
