namespace SchoolLibrary.Repositories;

public sealed class CoverStorage(IWebHostEnvironment environment)
{
    public string PathFor(int id) =>
        Path.Combine(environment.ContentRootPath, "App_Data", "BookCovers", $"{id}.cover");

    public bool Exists(int id) => File.Exists(PathFor(id));
}
