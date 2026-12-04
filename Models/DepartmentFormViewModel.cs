using System.ComponentModel.DataAnnotations;

namespace MiniDepartmentEmployeeMvc.Models;

public class DepartmentFormViewModel
{
    public int Id { get; set; }

    [Display(Name = "Tên phòng ban")]
    [Required(ErrorMessage = "Vui lòng nhập tên phòng ban.")]
    [StringLength(100, ErrorMessage = "Tên phòng ban không được vượt quá 100 ký tự.")]
    public string Name { get; set; } = string.Empty;
}
