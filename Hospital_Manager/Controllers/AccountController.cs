using Data_Hospital_Manager.Entities;
using Hospital_Manager.Core.Interfaces;
using Data_Hospital_Manager;
using Hospital_Manager.ViewModels.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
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
        private readonly HospitalDbContext context;
        public AccountController(
            SignInManager<User> signInManager,
            UserManager<User> userManager,
            IHospitalService hospitalService,
            IDoctorService doctorService,
            IPatientService patientService,
            HospitalDbContext context)
        {
            this.signInManager = signInManager;
            this.userManager = userManager;
            this.hospitalService = hospitalService;
            this.doctorService = doctorService;
            this.patientService = patientService;
            this.context = context;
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
            if (user == null || !(await signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: false)).Succeeded)
            {
                ModelState.AddModelError("", "Invalid username or password.");
                return View(model);
            }
            if (await userManager.IsInRoleAsync(user, "Doctor"))
            {
                var doctor = await doctorService.GetDoctorByUserIdAsync(user.Id);
                if(doctor == null || !doctor.IsAccepted)
                {
                    ModelState.AddModelError("", "Your account is not accepted yet. Please wait for approval.");
                    return View(model);
                }
            }
            var result = await signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: false);
            if (result.Succeeded)
            {
                return RedirectToAction("Index", "Hospital");
            }
            ModelState.AddModelError("", "Unable to sign in with these credentials.");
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
                else if (await hospitalService.GetHospitalByIdAsync(model.HospitalId.Value) == null)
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
            await using var transaction = await context.Database.BeginTransactionAsync();
            var result = await userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                var roleResult = await userManager.AddToRoleAsync(user, model.Role);
                if (!roleResult.Succeeded)
                {
                    await transaction.RollbackAsync();
                    foreach (var error in roleResult.Errors)
                    {
                        ModelState.AddModelError("", error.Description);
                    }
                    await PopulateRegisterDropdowns();
                    return View(model);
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
                        Specialty = model.Speciality!,
                        HospitalId = model.HospitalId!.Value,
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
                await transaction.CommitAsync();
                return RedirectToAction("Login");
            }
            await transaction.RollbackAsync();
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
