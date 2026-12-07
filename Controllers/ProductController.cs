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

    // GET: /api/Product/GetList?keyword=phone&pageIndex=1&pageSize=20
    [HttpGet]
    public async Task<ApiResponse<PageData<Product>>> GetList([FromQuery] ProductListRequest request)
    {
        var query = _db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(x => x.Name.Contains(keyword));
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(x => x.Id)
            .Skip((request.PageIndex - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync();

        return ApiResponse<PageData<Product>>.Ok(new PageData<Product>
        {
            Items = items,
            Total = total,
            PageIndex = request.PageIndex,
            PageSize = request.PageSize
        });
    }

    // GET: /api/Product/GetById?id=1
    [HttpGet]
    public async Task<ApiResponse<Product>> GetById([FromQuery] int id)
    {
        var product = await _db.Products.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);

        return product == null
            ? ApiResponse<Product>.Fail("商品不存在")
            : ApiResponse<Product>.Ok(product);
    }

    // POST: /api/Product/Create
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

    // POST: /api/Product/Update
    [HttpPost]
    public async Task<ApiResponse<bool>> Update([FromBody] ProductUpdateRequest request)
    {
        var product = await _db.Products.FirstOrDefaultAsync(x => x.Id == request.Id);
        if (product == null)
            return ApiResponse<bool>.Fail("商品不存在");

        product.Name = request.Name.Trim();
        product.Description = request.Description;
        product.Price = request.Price;
        product.Stock = request.Stock;
        product.UpdatedAt = DateTime.Now;

        await _db.SaveChangesAsync();
        return ApiResponse<bool>.Ok(true, "修改成功");
    }

    // POST: /api/Product/Delete?id=1
    [HttpPost]
    public async Task<ApiResponse<bool>> Delete([FromQuery] int id)
    {
        var product = await _db.Products.FirstOrDefaultAsync(x => x.Id == id);
        if (product == null)
            return ApiResponse<bool>.Fail("商品不存在");

        _db.Products.Remove(product);
        await _db.SaveChangesAsync();

        return ApiResponse<bool>.Ok(true, "删除成功");
    }
}
