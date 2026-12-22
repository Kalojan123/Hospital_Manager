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
        private readonly IAdminService _service;
        public AdminController(IAdminService service)
        {
            _service = service;
        }

        public async Task<IActionResult> PendingDoctors()
        {
            var doctors = await _service.GetPendingDoctorsAsync();
            return View(doctors);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AcceptDoctor(int id)
        {
            var result = await _service.AcceptDoctorAsync(id);
            if (result == null)
                return NotFound();
            return RedirectToAction("PendingDoctors");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectDoctor(int id)
        {
            var result = await _service.RejectDoctorAsync(id);
            if (result == null)
                return NotFound();
            return RedirectToAction("PendingDoctors");

        }
    }
}
