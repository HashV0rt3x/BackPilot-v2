using System.Linq.Expressions;
using Backup.Database.AppDbContexts;
using Backup.Database.IRepositorys;
using Backup.Domain.Commons;
using Microsoft.EntityFrameworkCore;

namespace Backup.Database.Repositorys;


public class GenericRepository<T> : IGenericRepository<T> where T : Auditble
{

    private readonly AppDbContext dbContext;
    private readonly DbSet<T> dbSet;

    public GenericRepository(AppDbContext dbContext)
    {
        this.dbContext = dbContext;
        this.dbSet = dbContext.Set<T>();
    }
    public IQueryable<T> GetAll(Expression<Func<T, bool>> expression = null, string[] includes = null)
    {
        IQueryable<T> query = expression == null ? dbSet.Where(item => item.DeletedBy == null) : dbSet.Where(item => item.DeletedBy == null).Where(expression);

        if (includes != null)
        {
            foreach (var include in includes)
            {
                if (!string.IsNullOrEmpty(include))
                    query = query.Include(include);
            }
        }
        return query;
    }

    public async ValueTask<T> GetAsync(Expression<Func<T, bool>> expression, string[] includes = null)
        => await GetAll(expression, includes).FirstOrDefaultAsync();

    public async ValueTask<T> CreateAsync(T entity) =>
        (await dbContext.AddAsync(entity)).Entity;

    public async ValueTask<bool> DeleteAsync(T entity)
    {
        //entity.State = ItemState.Deleted;
        Update(entity);
        await SaveChangesAsync();
        return true;
    }

    public T Update(T entity)
        => dbSet.Update(entity).Entity;


    public async ValueTask SaveChangesAsync()
        => await dbContext.SaveChangesAsync();

}