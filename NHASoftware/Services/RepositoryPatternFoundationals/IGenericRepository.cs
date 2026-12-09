using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.ChangeTracking;
namespace NHA.Website.Software.Services.RepositoryPatternFoundationals;
public interface IGenericRepository<T> where T : class
{
    public Task AddAsync(T entity, CancellationToken cancellationToken = default);
    public Task AddRange(IEnumerable<T> entities, CancellationToken cancellationToken = default);
    public IEnumerable<T> Find(Expression<Func<T, bool>> expression);
    public Task<IEnumerable<T>> GetAllAsync(CancellationToken cancellationToken = default);
    public Task<T?> GetByIdAsync(int? id, CancellationToken cancellationToken = default);
    public void Remove(T entity);
    public void RemoveRange(IEnumerable<T> entities);
    public EntityEntry<T> Update(T entity);
    public Task<int> CountAsync(Expression<Func<T, bool>> expression, CancellationToken cancellationToken = default);
    public Task<IEnumerable<T>> FindAsync(Expression<Func<T, bool>> expression, CancellationToken cancellationToken = default);
    public Task<IEnumerable<T>> FindWithoutTrackingAsync(Expression<Func<T, bool>> expression, CancellationToken cancellationToken = default);
    public Task<IEnumerable<T>> GetResultPageAsync(int pageNumber = 1, int pageSize = 25, CancellationToken cancellationToken = default);
}
