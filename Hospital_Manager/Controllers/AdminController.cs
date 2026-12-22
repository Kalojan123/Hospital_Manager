using Data_Hospital_Manager;
using Data_Hospital_Manager.Entities;
using Hospital_Manager.Core.Interfaces;
using Hospital_Manager.Core.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Hospital_Manager.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly IAdminService adminService;
        public AdminController(IAdminService adminService)
        {
            this.adminService = adminService;
        }

        public async Task<IActionResult> PendingDoctors()
        {
            var doctors = await adminService.GetPendingDoctorsAsync();

            return View(doctors);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AcceptDoctor(int id)
        {
            var result = await adminService.AcceptDoctorAsync(id);

            if (result == null) return NotFound();

            return RedirectToAction("PendingDoctors");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectDoctor(int id)
        {
            var result = await adminService.RejectDoctorAsync(id);

            if (result == null) return NotFound();

            return RedirectToAction("PendingDoctors");
        }
    }
}
