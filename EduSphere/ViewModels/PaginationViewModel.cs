namespace EduSphere.ViewModels;

public class PaginationViewModel
{
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
    public int TotalItems { get; set; }

    public int TotalPages =>
        PageSize <= 0
            ? 1
            : Math.Max(1, (int)Math.Ceiling(TotalItems / (double)PageSize));

    public bool HasPreviousPage => PageNumber > 1;
    public bool HasNextPage => PageNumber < TotalPages;

    public int StartItemIndex =>
        TotalItems == 0
            ? 0
            : ((PageNumber - 1) * PageSize) + 1;

    public int EndItemIndex =>
        TotalItems == 0
            ? 0
            : Math.Min(PageNumber * PageSize, TotalItems);
}

