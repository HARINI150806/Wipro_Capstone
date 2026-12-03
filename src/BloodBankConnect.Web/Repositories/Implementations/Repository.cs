using System.Linq.Expressions;
using BloodBankConnect.Web.Data;
using BloodBankConnect.Web.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BloodBankConnect.Web.Repositories.Implementations;

public class Repository<T> : IRepository<T> where T : class
{
    protected readonly BloodBankDbContext Context;
    protected readonly DbSet<T> DbSet;

    public Repository(BloodBankDbContext context)
    {
        Context = context;
        DbSet = context.Set<T>();
    }

    public virtual async Task<T?> GetByIdAsync(int id) => await DbSet.FindAsync(id);

    public virtual async Task<IReadOnlyList<T>> GetAllAsync() => await DbSet.AsNoTracking().ToListAsync();

    public virtual async Task<IReadOnlyList<T>> FindAsync(Expression<Func<T, bool>> predicate) =>
        await DbSet.AsNoTracking().Where(predicate).ToListAsync();

    public virtual async Task<bool> AnyAsync(Expression<Func<T, bool>> predicate) =>
        await DbSet.AnyAsync(predicate);

    public virtual async Task AddAsync(T entity) => await DbSet.AddAsync(entity);

    public virtual void Update(T entity) => DbSet.Update(entity);

    public virtual void Remove(T entity) => DbSet.Remove(entity);

    public virtual async Task<int> SaveChangesAsync() => await Context.SaveChangesAsync();
}
