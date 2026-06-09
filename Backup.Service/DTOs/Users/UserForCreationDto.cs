public class UserForCreationDto
{
    public string FullName { get; set; }
    public string Password { get; set; } = null!;
    public string Email { get; set; } = null!;
    public Guid RoleId { get; set; }
}
