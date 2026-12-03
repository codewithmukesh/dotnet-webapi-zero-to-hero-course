using Api.Data;
using FluentValidation;
using FusionMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace Api.Products;

public static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/products").WithTags("Products");

        group.MapPost("/", async (
            CreateProductRequest request,
            IValidator<CreateProductRequest> validator,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var validation = await validator.ValidateAsync(request, ct);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.ToDictionary());
            }

            var product = new Product
            {
                Id = Guid.CreateVersion7(),
                Name = request.Name,
                Sku = request.Sku,
                Price = request.Price,
                CreatedAt = DateTime.UtcNow
            };

            db.Products.Add(product);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/products/{product.Id}", product.Map().To<ProductDto>());
        });

        group.MapGet("/{id:guid}", async (
            Guid id,
            HybridCache cache,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var product = await cache.GetOrCreateAsync(
                $"product:{id}",
                async token =>
                {
                    var entity = await db.Products
                        .AsNoTracking()
                        .FirstOrDefaultAsync(p => p.Id == id, token);

                    return entity is null ? null : entity.Map().To<ProductDto>();
                },
                cancellationToken: ct);

            return product is null ? Results.NotFound() : Results.Ok(product);
        });

        return app;
    }
}
