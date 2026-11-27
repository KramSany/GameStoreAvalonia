using System.Linq.Expressions;

namespace GameStore.Application.Abstractions.Repositories;

/// <summary>Базовые операции записи. Чтение описывается в конкретных репозиториях.</summary>
public interface IRepository<TEntity> where TEntity : class
{
    void Add(TEntity entity);

    void Update(TEntity entity);

    void Remove(TEntity entity);
}
