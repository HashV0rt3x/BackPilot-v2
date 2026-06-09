using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;
using Backup.Database.AppDbContexts;
using Backup.Domain.Entitys;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
public class S3Service
{
    private readonly IAmazonS3 _s3Client;
    private readonly string _bucketName;
    private readonly string _ServiceURL;
    private readonly AppDbContext _dbContext;
    private readonly int _backupLimit;

    public S3Service(IAmazonS3 s3Client, IConfiguration configuration, AppDbContext dbContext)
    {
        _s3Client = s3Client;
        _bucketName = configuration["AWS:BucketName"] ?? throw new InvalidOperationException("AWS:BucketName is not configured");
        _backupLimit = configuration.GetValue<int>("AWS:BackupLimit", 12);
        _dbContext = dbContext;
    }

    public async Task<Guid> UploadFileAsync(string filePath, string key)
    {
        var fileTransferUtility = new TransferUtility(_s3Client);
        await fileTransferUtility.UploadAsync(filePath, _bucketName, key);

        var fileRecord = new FileRecord
        {
            S3Key = key,
            UploadDate = DateTime.UtcNow,
            FileName = Path.GetFileName(filePath)
        };

        _dbContext.FileRecords.Add(fileRecord);
        await _dbContext.SaveChangesAsync();

        return fileRecord.Id;
    }

    // public async Task<(Guid id, string url)> UploadFileAsync(string filePath, string key)
    // {
    //     var fileTransferUtility = new TransferUtility(_s3Client);
    //     await fileTransferUtility.UploadAsync(filePath, _bucketName, key);
    //
    //     var fileRecord = new FileRecord
    //     {
    //         S3Key = key,
    //         UploadDate = DateTime.UtcNow,
    //         FileName = Path.GetFileName(filePath)
    //     };
    //
    //     _dbContext.FileRecords.Add(fileRecord);
    //     await _dbContext.SaveChangesAsync();
    //
    //     string url = $"{_ServiceURL}/{_bucketName}/{key}";
    //
    //     return (fileRecord.Id, url);
    // }



    public async Task DownloadFileAsync(Guid fileId, string destinationPath)
    {
        var fileRecord = await _dbContext.FileRecords.FindAsync(fileId);
        if (fileRecord == null)
            throw new Exception("File not found in database.");

        var fileTransferUtility = new TransferUtility(_s3Client);
        await fileTransferUtility.DownloadAsync(destinationPath, _bucketName, fileRecord.S3Key);
    }
    public async Task<List<FileRecord>> GetAllFilesAsync()
    {
        return await _dbContext.FileRecords.ToListAsync();
    }
    
    public async Task<FileRecord?> GetFileByIdAsync(Guid id)
    {
        return await _dbContext.FileRecords.FindAsync(id);
    }
    
    public async Task<Guid> UploadFileWithLimitAsync(string filePath, string key, int maxFiles = 10)
    {
        // 1) Upload to S3
        var fileTransferUtility = new TransferUtility(_s3Client);
        await fileTransferUtility.UploadAsync(filePath, _bucketName, key);

        // 2) Save DB record
        var fileRecord = new FileRecord
        {
            S3Key = key,
            UploadDate = DateTime.UtcNow,
            FileName = Path.GetFileName(filePath)
        };

        _dbContext.FileRecords.Add(fileRecord);
        await _dbContext.SaveChangesAsync();

        // 3) Prefix (folder) ni aniqlash: "folder/sub/file.ext" -> "folder/sub"
        var lastSlash = key.LastIndexOf('/');
        var prefix = lastSlash >= 0 ? key.Substring(0, lastSlash) : string.Empty;

        // 4) Faqat shu folder (prefix) dagilarni olish
        // EF uchun StartsWith ba'zan translyatsiya qilinmaydi, shuning uchun Like ishlatamiz.
        var likePattern = string.IsNullOrEmpty(prefix) ? "%" : prefix + "/%";

        var filesInFolder = await _dbContext.FileRecords
            .Where(f => EF.Functions.Like(f.S3Key, likePattern))
            .OrderByDescending(f => f.UploadDate)
            .ThenByDescending(f => f.Id) // barqaror tartib uchun
            .ToListAsync();

        // 5) Limitdan ortiq qismini aniqlash
        var extraFiles = filesInFolder.Skip(_backupLimit).ToList();

        if (extraFiles.Count > 0)
        {
            // 6) Avval S3 dan o'chiramiz (parallel bo'lishi mumkin, lekin DB emas)
            foreach (var oldFile in extraFiles)
            {
                try
                {
                    await _s3Client.DeleteObjectAsync(_bucketName, oldFile.S3Key);
                }
                catch (Exception ex)
                {
                    // Xato bo'lsa log qilib, keyingisiga o'tamiz
                    Console.WriteLine($"O‘chirishda xatolik (S3): {oldFile.S3Key} -> {ex.Message}");
                }
            }

            // 7) Endi DBdan o'chiramiz (bitta oqimda)
            _dbContext.FileRecords.RemoveRange(extraFiles);
            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"O‘chirishda xatolik (DB): {ex.Message}");
            }
        }

        return fileRecord.Id;
    }


    //     
    //    public async Task<Guid> UploadFileWithLimitAsync(string filePath, string key, int maxFiles = 10)
    // {
    //     // 1) Yuklash
    //     var transfer = new TransferUtility(_s3Client);
    //     await transfer.UploadAsync(filePath, _bucketName, key);
    //
    //     // (ixtiyoriy) — DB ga yozib qo'yish
    //     var fileRecord = new FileRecord
    //     {
    //         S3Key = key,
    //         UploadDate = DateTime.UtcNow,
    //         FileName = Path.GetFileName(filePath)
    //     };
    //     _dbContext.FileRecords.Add(fileRecord);
    //     await _dbContext.SaveChangesAsync();
    //
    //     // 2) Prefix: "a/b/c.txt" -> "a/b/"
    //     var prefix = GetPrefix(key);
    //
    //     // 3) Prefix bo‘yicha barcha obyektlar
    //     var allObjects = await ListAllObjectsAsync(_bucketName, prefix);
    //
    //     // 4) Oxirgi maxFiles qoldirilib, ortiqchalari o‘chiriladi
    //     var extraObjects = allObjects
    //         .OrderByDescending(o => o.LastModified)
    //         .Skip(maxFiles)
    //         .Select(o => o.Key)
    //         .ToList();
    //
    //     if (extraObjects.Count > 0)
    //     {
    //         // — Batch delete (DeleteObjects) — MinIO/S3 ikkalasida ham ishlaydi
    //         var deleteReq = new DeleteObjectsRequest
    //         {
    //             BucketName = _bucketName,
    //             Objects = extraObjects.Select(k => new KeyVersion { Key = k }).ToList(),
    //             Quiet = true
    //         };
    //
    //         try
    //         {
    //             await _s3Client.DeleteObjectsAsync(deleteReq);
    //         }
    //         catch (DeleteObjectsException ex)
    //         {
    //             // Qisman o‘chirilganlar bo‘lishi mumkin — xatolarni log qilamiz
    //             foreach (var err in ex.Response.DeleteErrors)
    //             {
    //                 Console.WriteLine($"Delete failed: {err.Key} - {err.Code} - {err.Message}");
    //             }
    //         }
    //
    //
    //         // (ixtiyoriy) — DB ni sync qilish
    //         var toRemove = _dbContext.FileRecords.Where(f => extraObjects.Contains(f.S3Key));
    //         _dbContext.FileRecords.RemoveRange(toRemove);
    //         await _dbContext.SaveChangesAsync();
    //     }
    //
    //     return fileRecord.Id;
    // }
    //
    // private static string GetPrefix(string key)
    // {
    //     var idx = key.LastIndexOf('/');
    //     return idx >= 0 ? key.Substring(0, idx + 1) : string.Empty;
    // }
    //
    // private async Task<List<S3Object>> ListAllObjectsAsync(string bucketName, string prefix)
    // {
    //     var results = new List<S3Object>();
    //     string? continuationToken = null;
    //
    //     do
    //     {
    //         var req = new ListObjectsV2Request
    //         {
    //             BucketName = bucketName,
    //             Prefix = prefix,
    //             ContinuationToken = continuationToken
    //         };
    //
    //         var resp = await _s3Client.ListObjectsV2Async(req);
    //
    //         if (resp.S3Objects is { Count: > 0 })
    //         {
    //             // "folder/" placeholder obyektlarni tashlab ketamiz
    //             results.AddRange(resp.S3Objects.Where(o => !o.Key.EndsWith("/")));
    //         }
    //
    //         continuationToken = resp.IsTruncated == true ? resp.NextContinuationToken : null;
    //     }
    //     while (continuationToken != null);
    //
    //     return results;
    // }
    //
    //

}
