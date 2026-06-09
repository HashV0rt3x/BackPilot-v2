using System.Linq.Expressions;
using System.Text.Json;
using AutoMapper;
using Backup.Database.IRepositorys;
using Backup.Domain.Entitys;
using Backup.Service.DTOs.BotDtos;
using Backup.Service.Exceptions;
using Backup.Service.IServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Telegram.Bot;

namespace Backup.Service.Services;

public class BotService : IBotService
{
    private readonly IGenericRepository<Bot> _botRepository;
    private readonly IGenericRepository<DatabaseCreations> _dbRepository;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly string _pass;
    private readonly IMapper _mapper;
    private readonly ILogger<BotService> _logger;

    public BotService(
        IGenericRepository<Bot> botRepository,
        IGenericRepository<DatabaseCreations> dbRepository,
        IMapper mapper,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<BotService> logger)
    {
        _botRepository = botRepository;
        _dbRepository = dbRepository;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration.GetSection("AesEncription");
        _pass = _configuration["Bot"];
        _mapper = mapper;
        _logger = logger;
    }

    public async Task<List<BotForViewDto>> GetAllAsync(Expression<Func<Bot, bool>> filter = null, string[] includes = null)
    {
        _logger.LogInformation("Fetching all bots...");
        var bots = _botRepository.GetAll(filter, includes);
        var botDtos = _mapper.Map<List<BotForViewDto>>(bots).ToList();
        _logger.LogInformation("{Count} bots fetched.", botDtos.Count);
        return botDtos;
    }

    public async Task<BotForViewDto> GetAsync(Expression<Func<Bot, bool>> filter, string[] includes = null)
    {
        _logger.LogInformation("Fetching bot by filter...");

        var res = await _botRepository.GetAsync(filter, includes:["DatabaseCreations"]);
        if (res == null)
        {
            _logger.LogWarning("Bot not found for given filter.");
            throw new HttpStatusCodeException(404, "Bot not found");
        }
        res.Token= AesEncryptionService.Decrypt(res.Token,_pass);

        return _mapper.Map<BotForViewDto>(res);
    }

    public async Task<BotForViewDto> CreateAsync(BotForCreationDto forViewDto)
    {
        _logger.LogInformation("Creating bot...");

        var botName = await GetBotNameAsync(forViewDto.Token);
        if (botName == null)
        {
            _logger.LogWarning("Invalid bot token provided.");
            throw new HttpStatusCodeException(404, "Bot is not exist");
        }

        var exists = await _botRepository.GetAsync(p => p.BotName == botName);
        if (exists != null)
        {
            _logger.LogWarning("Bot already exists with name: {BotName}", botName);
            throw new HttpStatusCodeException(400, "Bot is already exist");
        }

        var mapped = _mapper.Map<Bot>(forViewDto);

        foreach (var item in forViewDto.DatabaseCreationsId)
        {
            mapped.DatabaseCreations.Add(await _dbRepository.GetAsync(p => p.Id == item));
        }
        
        mapped.BotName = botName;
        mapped.Token = AesEncryptionService.Encrypt(forViewDto.Token, _pass);

        await _botRepository.CreateAsync(mapped);
        await _botRepository.SaveChangesAsync();

        mapped.Token = AesEncryptionService.Decrypt(mapped.Token, _pass);
        _logger.LogInformation("Bot successfully created: {BotName}", botName);

        return _mapper.Map<BotForViewDto>(mapped);
    }

    public async Task<bool> DeleteAsync(Expression<Func<Bot, bool>> filter)
    {
        _logger.LogInformation("Attempting to delete bot...");

        var res = await _botRepository.GetAsync(filter);
        if (res == null)
        {
            _logger.LogWarning("Bot not found for deletion.");
            throw new HttpStatusCodeException(404, "Bot not found");
        }

        res.DeletedBy = Guid.NewGuid(); // Change if you have user context
        await _botRepository.DeleteAsync(res);
        await _botRepository.SaveChangesAsync();

        _logger.LogInformation("Bot successfully deleted: {BotName}", res.BotName);
        return true;
    }

    public async Task<BotForViewDto> UpdateAsync(Guid id, BotForCreationDto dto)
    {
        _logger.LogInformation("Updating bot with ID: {BotId}", id);

        var botName = await GetBotNameAsync(dto.Token);
        if (botName == null)
        {
            _logger.LogWarning("Invalid bot token during update.");
            throw new HttpStatusCodeException(404, "Bot is not exist");
        }

        var existing = await _botRepository.GetAsync(item => item.Id == id);
        if (existing == null)
        {
            _logger.LogWarning("Bot not found in DB for update: {BotId}", id);
            throw new HttpStatusCodeException(404, "Bot is not exist in your DB");
        }

        dto.Token = AesEncryptionService.Encrypt(dto.Token, _pass);
        _mapper.Map(dto, existing);
        existing.BotName = botName;
        existing.UpdatedAt = DateTime.UtcNow;
        existing.UpdatedBy = Guid.NewGuid();

        _botRepository.Update(existing);
        await _botRepository.SaveChangesAsync();

        existing.Token = AesEncryptionService.Decrypt(existing.Token, _pass);
        _logger.LogInformation("Bot updated successfully: {BotName}", botName);

        return _mapper.Map<BotForViewDto>(existing);
    }

    public async Task SendMessage(Guid Id, string db)
    {
        _logger.LogInformation("Sending Telegram message for DB: {Database} using bot ID: {BotId}", db, Id);

        var bot = await _botRepository.GetAsync(item => item.Id == Id);
        if (bot == null)
        {
            _logger.LogWarning("Bot not found for sending message: {BotId}", Id);
            return;
        }

        var botToken = AesEncryptionService.Decrypt(bot.Token, _pass);
        var botClient = new TelegramBotClient(botToken);
        var allowedUserIds = bot.Ids.Select(id => long.Parse(id)).ToList();
        string message = $"{db}";

        foreach (var userId in allowedUserIds)
        {
            try
            {
                await botClient.SendMessage(chatId: userId, text: message);
                _logger.LogInformation("Message sent to user: {UserId}", userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send message to user: {UserId}", userId);
            }
        }
    }

    public async Task<string?> GetBotNameAsync(string token)
    {
        _logger.LogInformation("Validating Telegram bot token...");

        try
        {
            var baseUrl = _configuration["TelegramBot:BaseUrl"]?.TrimEnd('/') ?? "https://api.telegram.org";
            var client = _httpClientFactory.CreateClient();
            var response = await client.GetAsync($"{baseUrl}/bot{token}/getMe");

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Bot token validation failed. StatusCode: {StatusCode}", response.StatusCode);
                return null;
            }

            var content = await response.Content.ReadAsStringAsync();
            using var jsonDoc = JsonDocument.Parse(content);
            var root = jsonDoc.RootElement;

            var username = root.GetProperty("result").GetProperty("username").GetString();
            _logger.LogInformation("Bot username resolved: {Username}", username);
            return username;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating bot token.");
            return null;
        }
    }
}