using Data_Hospital_Manager.Entities;
using Hospital_Manager.Core.Interfaces;
using Hospital_Manager.ViewModels.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore.SqlServer.Query.Internal;
using System.Threading.Tasks;

namespace Hospital_Manager.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<User> signInManager;
        private readonly UserManager<User> userManager;
        private readonly IHospitalService hospitalService;
        private readonly IDoctorService doctorService;
        private readonly IPatientService patientService;
        public AccountController(
            SignInManager<User> signInManager,
            UserManager<User> userManager,
            IHospitalService hospitalService,
            IDoctorService doctorService,
            IPatientService patientService)
        {
            this.signInManager = signInManager;
            this.userManager = userManager;
            this.hospitalService = hospitalService;
            this.doctorService = doctorService;
            this.patientService = patientService;
        }
        private async Task PopulateRegisterDropdowns()
        {
            ViewBag.Hospitals = new SelectList(await hospitalService.GetAllHospitalsAsync(),"Id","Name");
        }
        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }
            var user = await userManager.FindByNameAsync(model.UserName);
            if (user != null && await userManager.IsInRoleAsync(user, "Doctor"))
            {
                var doctor = await doctorService.GetDoctorByUserAsync(user.Id);
                if(doctor != null && !doctor.IsAccepted)
                {
                    ModelState.AddModelError("", "Your account is not accepted yet. Please wait for approval.");
                    return View(model);
                }
            }
            ModelState.AddModelError("", "Invalid username or password.");
            return View(model);
        }
        [HttpGet]
        public async Task<IActionResult> Register()
        {
            await PopulateRegisterDropdowns();
            return View();
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (model.Role != "Doctor" && model.Role != "Patient")
            {
                ModelState.AddModelError("Role", "Select valid role.");
            }
            else if (model.Role == "Doctor")
            {
                if (string.IsNullOrWhiteSpace(model.Speciality))
                {
                    ModelState.AddModelError("Speciality", "Invalid speciality");
                }
                if (model.HospitalId == null || model.HospitalId <= 0)
                {
                    ModelState.AddModelError("HospitalId", "Select valid hospital.");
                }
                if (string.IsNullOrWhiteSpace(model.PhoneNumber))
                {
                    ModelState.AddModelError("PhoneNumber", "Invalid phone number.");
                }
                if (string.IsNullOrEmpty(model.Email))
                {
                    ModelState.AddModelError("Email", "Invalid email.");
                }
            }
            if (!ModelState.IsValid)
            {
                return View(model);
            }
            var user = new User
            {
                Id = Guid.NewGuid(),
                FirstName = model.FirstName,
                LastName = model.LastName,
                UserName = model.UserName,
                Email = model.Email
            };
            var result = await userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                var roleResult = await userManager.CreateAsync(user, model.Role);
                if (!roleResult.Succeeded)
                {
                    throw new Exception("Role assignment failed.");
                }
                if (model.Role == "Doctor")
                {
                    var doctor = new Doctor
                    {
                        UserId = user.Id,
                        FirstName = model.FirstName,
                        LastName = model.LastName,
                        Email = model.Email,
                        PhoneNumber = model.PhoneNumber,
                        IsAccepted = false
                    };
                    await doctorService.AddDoctorAsync(doctor);
                }
                else
                {
                    var patient = new Patient
                    {
                        UserId = user.Id,
                        FirstName = model.FirstName,
                        LastName = model.LastName,
                        Email = model.Email,
                        PhoneNumber = model.PhoneNumber
                    };
                    await patientService.AddPatientAsync(patient);
                }
                return RedirectToAction("Login");
            }
            foreach(var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }
            await PopulateRegisterDropdowns();

            return View(model);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await signInManager.SignOutAsync();

            return RedirectToAction("Login", "Account");
        }
        [AllowAnonymous]
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }
    }
}
