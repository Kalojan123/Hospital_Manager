using System.ComponentModel.DataAnnotations;

namespace Hospital_Manager.ViewModels.User
{
    public class RegisterViewModel
    {
        [Required]
        [StringLength(30, MinimumLength = 2)]
        public string FirstName { get; set; } = string.Empty;
        [Required]
        [StringLength(30, MinimumLength = 2)]
        public string LastName { get; set; } = string.Empty;
        [Required]
        public string UserName {  get; set; } =string.Empty;
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;
        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
        [Required]
        [DataType(DataType.Password)]
        [Compare("Password")]
        public string ConfirmPassword { get; set; } = string.Empty;
        [Required]
        public string Role {  get; set; } = string.Empty;
        [Required]
        [Phone]
        public string PhoneNumber { get; set; } = string.Empty;
        [StringLength(50)]
        public string? Speciality {  get; set; }
        public int? HospitalId { get; set; }
    }
}
