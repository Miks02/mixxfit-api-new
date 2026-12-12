using MixxFit.Api.Common.Interfaces;

namespace MixxFit.Api.Infrastructure.Decorators;

public static class DecoratorRegistration
{
    public static void AddDecorators(this IServiceCollection services)
    {
        services.Decorate(typeof(IHandler<,>), typeof(LoggingDecorator<,>));
    }
}