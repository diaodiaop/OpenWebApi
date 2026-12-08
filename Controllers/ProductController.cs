using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenWebApi.Common;
using OpenWebApi.Data;
using OpenWebApi.Dtos;
using OpenWebApi.Models;

namespace OpenWebApi.Controllers;

[ApiController]
[Route("api/[controller]/[action]")]
public sealed class ProductController : ControllerBase
{
    private readonly AppDbContext _db;

    public ProductController(AppDbContext db)
    {
        _db = db;
    }

    #region 查询接口

    /// <summary>动态条件分页查询商品。</summary>
    [HttpPost]
    public async Task<ApiResponse<PageData<Product>>> GetList([FromBody] ProductListRequest request)
    {
        var query = _db.Products.AsNoTracking()
            .ApplyFilters(request.Filters)
            .ApplyOrders(request.Orders);

        var total = await query.CountAsync();
        var page = Math.Max(1, request.Page);
        var size = Math.Clamp(request.Size, 1, 200);
        var items = await query.Skip((page - 1) * size).Take(size).ToListAsync();

        return ApiResponse<PageData<Product>>.Ok(new PageData<Product>
        {
            Items = items,
            Total = total,
            PageIndex = page,
            PageSize = size
        });
    }

    [HttpGet]
    public async Task<ApiResponse<Product>> GetById([FromQuery] int id)
    {
        var product = await _db.Products.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return product == null
            ? ApiResponse<Product>.Fail("商品不存在")
            : ApiResponse<Product>.Ok(product);
    }

    #endregion

    #region 写入接口

    [HttpPost]
    public async Task<ApiResponse<int>> Create([FromBody] ProductCreateRequest request)
    {
        var product = new Product
        {
            Name = request.Name.Trim(),
            Description = request.Description,
            Price = request.Price,
            Stock = request.Stock,
            CreatedAt = DateTime.Now
        };

        _db.Products.Add(product);
        await _db.SaveChangesAsync();
        return ApiResponse<int>.Ok(product.Id, "新增成功");
    }

    [HttpPost]
    public async Task<ApiResponse<bool>> Update([FromBody] ProductUpdateRequest request)
    {
        var product = await _db.Products.FirstOrDefaultAsync(x => x.Id == request.Id);
        if (product == null) return ApiResponse<bool>.Fail("商品不存在");

        product.Name = request.Name.Trim();
        product.Description = request.Description;
        product.Price = request.Price;
        product.Stock = request.Stock;
        product.UpdatedAt = DateTime.Now;

        await _db.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true, "修改成功");
    }

    [HttpPost]
    public async Task<ApiResponse<bool>> Delete([FromQuery] int id)
    {
        var product = await _db.Products.FirstOrDefaultAsync(x => x.Id == id);
        if (product == null) return ApiResponse<bool>.Fail("商品不存在");

        _db.Products.Remove(product);
        await _db.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true, "删除成功");
    }

    #endregion
}
