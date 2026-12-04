using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MiniDepartmentEmployeeMvc.Models;

public class EmployeeFormViewModel
{
    public int Id { get; set; }

    [Display(Name = "Tên nhân viên")]
    [Required(ErrorMessage = "Vui lòng nhập tên nhân viên.")]
    [StringLength(100, ErrorMessage = "Tên nhân viên không được vượt quá 100 ký tự.")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Phòng ban")]
    [Required(ErrorMessage = "Vui lòng chọn phòng ban.")]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn phòng ban hợp lệ.")]
    public int? DepartmentId { get; set; }

    [BindNever]
    public List<SelectListItem> Departments { get; set; } = [];
}
