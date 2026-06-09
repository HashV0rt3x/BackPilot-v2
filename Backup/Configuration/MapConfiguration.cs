using AutoMapper;
using Backup.Domain.Entitys;
using Backup.Service.DTOs.BotDtos;
using Backup.Service.DTOs.DatabaseDtos;
using Backup.Service.DTOs.LogDtos;
using Backup.Service.DTOs.Permissins;
using Backup.Service.DTOs.Roles;
using Backup.Service.DTOs.TokenDtos;
using Backup.Service.DTOs.Users;

namespace Backup.Configuration;

public class MapConfiguration : Profile
{
    public MapConfiguration()
    {
        //User
        CreateMap<UserForCreationDto, User>().ReverseMap();
        CreateMap<UserForUpdateDto, User>().ReverseMap();
        CreateMap<UserForViewDto, User>()
            .ForMember(dest => dest.Role, opt => opt.MapFrom(src =>
                src.RoleName != null ? new Role { Name = src.RoleName } : null))
            .ReverseMap()
            .ForMember(dest => dest.RoleName, opt => opt.MapFrom(src =>
                src.Role != null ? src.Role.Name : null));


        
        
        CreateMap<Bot, BotForViewDto>()
            .ForMember(dest => dest.DatabaseCreationsId, opt => opt.MapFrom(src => src.DatabaseCreations.Select(d => d.Id)))
            .ReverseMap();

        CreateMap<Bot, BotForCreationDto>().ReverseMap();
        
        //Database
        CreateMap<DatabaseCreations, DatabaseForViewDto>().ReverseMap();
        CreateMap<DatabaseCreations, DatabaseForCreationDto>().ReverseMap();
        
        
        CreateMap<Log, LogDto>().ReverseMap();
        
        //Permissin
        CreateMap<PermissionForCreationDto, Permission>().ReverseMap();
        CreateMap<PermissionForUpdateDto, Permission>().ReverseMap();
        CreateMap<PermissionForViewDto, Permission>().ReverseMap();

        CreateMap<Dictionary<string, Dictionary<string, bool>>, PermissionDto>().ReverseMap();
        
        CreateMap<RoleForCreationDto, Role>().ReverseMap();
        CreateMap<RoleForUpdateDto, Role>().ReverseMap();
        CreateMap<RoleForViewDto, Role>()
            .ForMember(dest => dest.Name, opt => opt.MapFrom(src => src.Name))
            .ReverseMap()
            .ForMember(dest => dest.Description, opt => opt.MapFrom(src => src.Description));


        //Token
        CreateMap<TokenForCreationDto, Token>().ReverseMap();
        CreateMap<TokenForViewDto, Token>().ReverseMap();
    }
}