public class UserForUpdateDto
{
    public string FullName { get; set; }
    public string Email { get; set; } = null!;
    public Guid RoleId { get; set; }
}
