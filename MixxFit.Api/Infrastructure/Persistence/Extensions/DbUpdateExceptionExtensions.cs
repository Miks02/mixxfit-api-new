using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MixxFit.Api.Infrastructure.Persistence.Extensions;

public static class DbUpdateExceptionExtensions

{
    public static bool IsUniqueViolation(this DbUpdateException ex, string constraintName)
    {
        return ex.InnerException is PostgresException pgEx
               && pgEx.SqlState == PostgresErrorCodes.UniqueViolation
               && pgEx.ConstraintName == constraintName;
    }
    
    public static bool IsCheckViolation(this DbUpdateException ex, string constraintName)
    {
        return ex.InnerException is PostgresException pgEx
               && pgEx.SqlState == PostgresErrorCodes.CheckViolation
               && pgEx.ConstraintName == constraintName;
    }
}