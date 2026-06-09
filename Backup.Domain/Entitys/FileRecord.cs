using Backup.Domain.Commons;

namespace Backup.Domain.Entitys;

public class FileRecord : Auditble
{
    public string S3Key { get; set; }
    public DateTime UploadDate { get; set; }
    public string FileName { get; set; }
}