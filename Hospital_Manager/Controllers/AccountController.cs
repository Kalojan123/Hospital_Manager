using Data_Hospital_Manager.Entities;
using Hospital_Manager.Core.Interfaces;
using Hospital_Manager.ViewModels.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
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
        public AccountController(SignInManager<User> signInManager,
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
                var doctor = await doctorService.GetDoctorByUserIdAsync(user.Id);
                if (doctor == null || !doctor.IsAccepted)
                {
                    ModelState.AddModelError("", "Your account is not accepted yet.");
                    return View(model);
                }
            }
            var result = await signInManager.PasswordSignInAsync(model.UserName, model.Password, model.RememberMe, lockoutOnFailure: false);
            if (result.Succeeded)
            {
                return RedirectToAction("Index", "Hospital");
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
            if (model.Role == "Doctor")
            {
                if (string.IsNullOrWhiteSpace(model.Speciality))
                {
                    ModelState.AddModelError("Speciality", "Enter speciality.");
                }

                var hospitals = await hospitalService.GetAllHospitalsAsync();

                if (!hospitals.Any(h => h.Id == model.HospitalId))
                {
                    ModelState.AddModelError("HospitalId", "Select hospital.");
                }
            }
            if (!ModelState.IsValid)
            {
                await PopulateRegisterDropdowns();
                return View(model);
            }
            var user = new User
            {
                Id = Guid.NewGuid(),
                FirstName = model.FirstName,
                LastName = model.LastName,
                UserName = model.UserName,
                Email = model.Email,
                PhoneNumber = model.PhoneNumber
            };

            var result = await userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                var roleResult = await userManager.AddToRoleAsync(user, model.Role);
                if (roleResult.Succeeded)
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
                        Specialty = model.Speciality,
                        HospitalId = model.HospitalId!.Value,
                        IsAccepted = true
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
