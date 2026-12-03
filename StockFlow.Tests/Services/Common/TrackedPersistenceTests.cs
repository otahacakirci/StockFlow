using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Infrastructure.Data.Repositories;

namespace StockFlow.Tests.Services.Common;

public sealed class TrackedPersistenceTests
{
    [Fact]
    public async Task SaveChangesAsync_WhenPersistenceFails_LogsClearsTrackerAndRethrowsSameException()
    {
        var failure = new TestPersistenceException();
        await using var dbContext = CreateThrowingContext(failure);
        dbContext.Customers.Add(new Customer { Name = "Tracked customer" });
        Exception? loggedException = null;

        var thrown = await Assert.ThrowsAsync<TestPersistenceException>(() =>
            TrackedPersistence.SaveChangesAsync(
                new CustomerRepository(dbContext),
                exception => loggedException = exception,
                CancellationToken.None));

        Assert.Same(failure, thrown);
        Assert.Same(failure, loggedException);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task SaveChangesAsync_WhenCancelled_ClearsTrackerWithoutLoggingAndRethrows()
    {
        var cancellation = new OperationCanceledException();
        await using var dbContext = CreateThrowingContext(cancellation);
        dbContext.Customers.Add(new Customer { Name = "Tracked customer" });
        var logCalled = false;

        var thrown = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            TrackedPersistence.SaveChangesAsync(
                new CustomerRepository(dbContext),
                _ => logCalled = true,
                CancellationToken.None));

        Assert.Same(cancellation, thrown);
        Assert.False(logCalled);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task TrySaveChangesAsync_WhenConcurrencyConflict_LogsExpectedClearsTrackerAndReturnsError()
    {
        var conflict = new DbUpdateConcurrencyException("Test satır sürümü çakışması.");
        await using var dbContext = CreateThrowingContext(conflict);
        dbContext.Customers.Add(new Customer { Name = "Tracked customer" });
        Exception? loggedConflict = null;
        var unexpectedLogged = false;

        var error = await TrackedPersistence.TrySaveChangesAsync(
            new CustomerRepository(dbContext),
            ExpectingConcurrencyConflict(),
            (exception, _) => loggedConflict = exception,
            _ => unexpectedLogged = true,
            CancellationToken.None);

        Assert.Same(ConflictError, error);
        Assert.Same(conflict, loggedConflict);
        Assert.False(unexpectedLogged);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task TrySaveChangesAsync_WhenConcurrencyConflictIsNotExpected_LogsUnexpectedAndRethrows()
    {
        var conflict = new DbUpdateConcurrencyException("Test satır sürümü çakışması.");
        await using var dbContext = CreateThrowingContext(conflict);
        dbContext.Customers.Add(new Customer { Name = "Tracked customer" });
        var expectedLogged = false;
        Exception? loggedException = null;

        var thrown = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            TrackedPersistence.TrySaveChangesAsync(
                new CustomerRepository(dbContext),
                new ExpectedSaveFailures(new Dictionary<PersistenceConstraint, ServiceError>()),
                (_, _) => expectedLogged = true,
                exception => loggedException = exception,
                CancellationToken.None));

        Assert.Same(conflict, thrown);
        Assert.Same(conflict, loggedException);
        Assert.False(expectedLogged);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task TrySaveChangesAsync_WhenOtherFailure_LogsUnexpectedClearsTrackerAndRethrows()
    {
        var failure = new TestPersistenceException();
        await using var dbContext = CreateThrowingContext(failure);
        dbContext.Customers.Add(new Customer { Name = "Tracked customer" });
        var expectedLogged = false;
        Exception? loggedException = null;

        var thrown = await Assert.ThrowsAsync<TestPersistenceException>(() =>
            TrackedPersistence.TrySaveChangesAsync(
                new CustomerRepository(dbContext),
                ExpectingConcurrencyConflict(),
                (_, _) => expectedLogged = true,
                exception => loggedException = exception,
                CancellationToken.None));

        Assert.Same(failure, thrown);
        Assert.Same(failure, loggedException);
        Assert.False(expectedLogged);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    [Fact]
    public async Task TrySaveChangesAsync_WhenCancelled_ClearsTrackerWithoutLoggingAndRethrows()
    {
        var cancellation = new OperationCanceledException();
        await using var dbContext = CreateThrowingContext(cancellation);
        dbContext.Customers.Add(new Customer { Name = "Tracked customer" });
        var logCalled = false;

        var thrown = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            TrackedPersistence.TrySaveChangesAsync(
                new CustomerRepository(dbContext),
                ExpectingConcurrencyConflict(),
                (_, _) => logCalled = true,
                _ => logCalled = true,
                CancellationToken.None));

        Assert.Same(cancellation, thrown);
        Assert.False(logCalled);
        Assert.Empty(dbContext.ChangeTracker.Entries());
    }

    private static readonly ServiceError ConflictError = new(
        ServiceErrorCategory.Conflict,
        "test.concurrency_conflict",
        "Test çakışması.");

    private static ExpectedSaveFailures ExpectingConcurrencyConflict()
    {
        return new ExpectedSaveFailures(new Dictionary<PersistenceConstraint, ServiceError>(), ConflictError);
    }

    private static ApplicationDbContext CreateThrowingContext(Exception exception)
    {
        return new ThrowingApplicationDbContext(exception);
    }

    private sealed class ThrowingApplicationDbContext(Exception exception)
        : ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=unused")
            .Options)
    {
        public override Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromException<int>(exception);
        }
    }

    private sealed class TestPersistenceException : Exception;
}
