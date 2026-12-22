using Data_Hospital_Manager;
using Data_Hospital_Manager.Entities;
using Hospital_Manager.Controllers;
using Hospital_Manager.Core.Interfaces;
using Hospital_Manager.Core.Services;
using Hospital_Manager.ViewModels.User;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hospital_Manager.Tests;

public sealed class AccountAndServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ServiceProvider provider = null!;
    private AsyncServiceScope scope;
    private IServiceProvider Services => scope.ServiceProvider;
    private HospitalDbContext Context => Services.GetRequiredService<HospitalDbContext>();
    private UserManager<User> Users => Services.GetRequiredService<UserManager<User>>();
    private HttpContext httpContext = null!;

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddControllersWithViews();
        services.AddDbContext<HospitalDbContext>(options => options.UseSqlite(connection));
        services.AddIdentity<User, IdentityRole<Guid>>()
            .AddEntityFrameworkStores<HospitalDbContext>().AddDefaultTokenProviders();
        services.AddScoped<IDoctorService, DoctorService>();
        services.AddScoped<IPatientService, PatientService>();
        services.AddScoped<IHospitalService, HospitalService>();
        services.AddScoped<IAdminService, AdminService>();
        provider = services.BuildServiceProvider();
        scope = provider.CreateAsyncScope();
        httpContext = new DefaultHttpContext { RequestServices = Services };
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("localhost");
        Services.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;
        Services.GetRequiredService<SignInManager<User>>().Context = httpContext;
        await Context.Database.EnsureCreatedAsync();
        var roles = Services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in new[] { "Admin", "Doctor", "Patient" })
            Assert.True((await roles.CreateAsync(new IdentityRole<Guid>(role))).Succeeded);
    }

    public async Task DisposeAsync()
    {
        await scope.DisposeAsync();
        await provider.DisposeAsync();
        await connection.DisposeAsync();
    }

    private AccountController Controller() => new(
        Services.GetRequiredService<SignInManager<User>>(), Users,
        Services.GetRequiredService<IHospitalService>(),
        Services.GetRequiredService<IDoctorService>(),
        Services.GetRequiredService<IPatientService>(), Context)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = httpContext, RouteData = new RouteData(),
            ActionDescriptor = new ControllerActionDescriptor()
        }
    };

    private static RegisterViewModel Registration(string role = "Doctor") => new()
    {
        FirstName = "Test", LastName = "Person", UserName = "testuser",
        Email = "test@example.com", PhoneNumber = "0888888888",
        Password = "ValidPass123!", ConfirmPassword = "ValidPass123!",
        Role = role, Speciality = "Cardiology", HospitalId = 1
    };

    [Theory]
    [InlineData("Doctor")]
    [InlineData("Patient")]
    public async Task RegistrationCreatesAccountRoleAndLinkedProfile(string role)
    {
        var model = Registration(role);
        var result = Assert.IsType<RedirectToActionResult>(await Controller().Register(model));
        Assert.Equal("Login", result.ActionName);
        Context.ChangeTracker.Clear();
        var user = await Users.FindByNameAsync(model.UserName);
        Assert.NotNull(user);
        Assert.True(await Users.IsInRoleAsync(user, role));
        if (role == "Doctor")
        {
            var doctor = await Context.Doctors.SingleAsync(d => d.UserId == user.Id);
            Assert.Equal(model.Speciality, doctor.Specialty);
            Assert.Equal(model.HospitalId, doctor.HospitalId);
            Assert.False(doctor.IsAccepted);
        }
        else
            Assert.True(await Context.Patients.AnyAsync(p => p.UserId == user.Id));
    }

    [Fact]
    public async Task FailedProfileCreationRollsBackIdentityAccount()
    {
        await Context.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER RejectDoctorInsert BEFORE INSERT ON Doctors
            BEGIN SELECT RAISE(ABORT, 'Simulated profile failure'); END;
            """);
        await Assert.ThrowsAsync<DbUpdateException>(() => Controller().Register(Registration()));
        Context.ChangeTracker.Clear();
        Assert.False(await Context.Users.AnyAsync(u => u.UserName == "testuser"));
        Assert.False(await Context.UserRoles.AnyAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(999)]
    public async Task InvalidHospitalRedisplaysDropdownWithoutCreatingAccount(int hospitalId)
    {
        var model = Registration();
        model.HospitalId = hospitalId;
        var controller = Controller();
        Assert.IsType<ViewResult>(await controller.Register(model));
        Assert.False(controller.ModelState.IsValid);
        Assert.NotNull(controller.ViewData["Hospitals"]);
        Assert.False(await Context.Users.AnyAsync());
    }

    [Fact]
    public async Task MissingRoleRollsBackIdentityAccount()
    {
        var roles = Services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var doctorRole = (await roles.FindByNameAsync("Doctor"))!;
        Assert.True((await roles.DeleteAsync(doctorRole)).Succeeded);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Controller().Register(Registration()));
        Context.ChangeTracker.Clear();
        Assert.False(await Context.Users.AnyAsync());
        Assert.False(await Context.Doctors.AnyAsync(d => !d.IsAccepted));
    }

    [Fact]
    public async Task DuplicateUsernameRedisplaysDropdownAndPreservesExistingAccount()
    {
        await Controller().Register(Registration("Patient"));
        var controller = Controller();
        Assert.IsType<ViewResult>(await controller.Register(Registration("Patient")));
        Assert.False(controller.ModelState.IsValid);
        Assert.NotNull(controller.ViewData["Hospitals"]);
        Assert.Equal(1, await Context.Users.CountAsync());
    }

    [Fact]
    public async Task DeletedHospitalCannotBeUsedForRegistration()
    {
        var hospital = await Context.Hospitals.FindAsync(1);
        hospital!.IsDeleted = true;
        await Context.SaveChangesAsync();
        var controller = Controller();
        Assert.IsType<ViewResult>(await controller.Register(Registration()));
        Assert.False(controller.ModelState.IsValid);
        Assert.False(await Context.Users.AnyAsync());
    }

    [Fact]
    public async Task InvalidModelRepopulatesDropdown()
    {
        var controller = Controller();
        controller.ModelState.AddModelError("UserName", "Required");
        Assert.IsType<ViewResult>(await controller.Register(Registration("Patient")));
        Assert.NotNull(controller.ViewData["Hospitals"]);
        Assert.False(await Context.Users.AnyAsync());
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Patient")]
    [InlineData("Doctor")]
    public async Task ValidCredentialsSignInApprovedUsers(string role)
    {
        var model = Registration(role == "Admin" ? "Patient" : role);
        await Controller().Register(model);
        var user = (await Users.FindByNameAsync(model.UserName))!;
        if (role == "Admin") Assert.True((await Users.AddToRoleAsync(user, "Admin")).Succeeded);
        if (role == "Doctor")
        {
            var doctor = await Context.Doctors.SingleAsync(d => d.UserId == user.Id);
            await Services.GetRequiredService<IAdminService>().AcceptDoctorAsync(doctor.Id);
        }
        var result = Assert.IsType<RedirectToActionResult>(await Controller().Login(new LoginViewModel
        {
            UserName = model.UserName, Password = model.Password, RememberMe = true
        }));
        Assert.Equal("Hospital", result.ControllerName);
        Assert.Contains(".AspNetCore.Identity.Application", httpContext.Response.Headers.SetCookie.ToString());
    }

    [Theory]
    [InlineData("ValidPass123!")]
    [InlineData("Incorrect123!")]
    public async Task PendingDoctorCannotSignIn(string password)
    {
        await Controller().Register(Registration());
        var controller = Controller();
        Assert.IsType<ViewResult>(await controller.Login(new LoginViewModel
        {
            UserName = "testuser", Password = password
        }));
        Assert.False(controller.ModelState.IsValid);
        Assert.Empty(httpContext.Response.Headers.SetCookie.ToString());
    }

    [Fact]
    public async Task ApprovedUserWithWrongPasswordCannotSignIn()
    {
        await Controller().Register(Registration("Patient"));
        Assert.IsType<ViewResult>(await Controller().Login(new LoginViewModel
        {
            UserName = "testuser", Password = "Incorrect123!"
        }));
        Assert.Empty(httpContext.Response.Headers.SetCookie.ToString());
    }

    [Fact]
    public async Task RejectionDeletesAccountInFreshTrackingContext()
    {
        await Controller().Register(Registration());
        var id = await Context.Doctors.Where(d => !d.IsAccepted).Select(d => d.Id).SingleAsync();
        Context.ChangeTracker.Clear();
        Assert.NotNull(await Services.GetRequiredService<IAdminService>().RejectDoctorAsync(id));
        Assert.False(await Context.Doctors.AnyAsync(d => d.Id == id));
        Assert.False(await Context.Users.AnyAsync(u => u.UserName == "testuser"));
    }

    [Fact]
    public async Task PendingDoctorsStayPrivateUntilApproved()
    {
        await Controller().Register(Registration());
        var doctors = Services.GetRequiredService<IDoctorService>();
        var pending = await Context.Doctors.SingleAsync(d => !d.IsAccepted);
        Assert.DoesNotContain(await doctors.GetAllDoctorsAsync(), d => d.Id == pending.Id);
        var controller = new DoctorController(doctors, Services.GetRequiredService<IHospitalService>())
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };
        Assert.IsType<NotFoundResult>(await controller.Details(pending.Id));
        await Services.GetRequiredService<IAdminService>().AcceptDoctorAsync(pending.Id);
        Assert.Contains(await doctors.GetAllDoctorsAsync(), d => d.Id == pending.Id);
        Assert.IsType<ViewResult>(await controller.Details(pending.Id));
    }

    [Fact]
    public async Task MinimumBedsIncludesBoundaryAndDeletedHospitalsStayHidden()
    {
        var hospitals = Services.GetRequiredService<IHospitalService>();
        Assert.Contains(await hospitals.GetAllHospitalsAsync(minBeds: 200), h => h.Id == 1);
        var deleted = new Hospital
        {
            Name = "Deleted", Address = "Test", Email = "test@example.com",
            PhoneNumber = "0888888888", BedsCount = 250, IsDeleted = true
        };
        await hospitals.AddHospitalAsync(deleted);
        Assert.Null(await hospitals.GetHospitalByIdAsync(deleted.Id));
        Assert.DoesNotContain(await hospitals.GetAllHospitalsAsync(), h => h.Id == deleted.Id);
    }
}
