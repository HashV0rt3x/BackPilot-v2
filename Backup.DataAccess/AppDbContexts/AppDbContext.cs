using Backup.Domain.Entitys;
using Microsoft.EntityFrameworkCore;

namespace Backup.Database.AppDbContexts;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public virtual DbSet<DatabaseCreations> Databases { get; set; }
    public virtual DbSet<Log> Logs { get; set; }
    public virtual DbSet<Bot> Bots { get; set; }
    public virtual DbSet<Permission> Permissions { get; set; }
    public virtual DbSet<Role> Roles { get; set; }
    public virtual DbSet<User> Users { get; set; }
    public virtual DbSet<Token> Tokens { get; set; }
    public virtual  DbSet<FileRecord> FileRecords { get; set; }
}