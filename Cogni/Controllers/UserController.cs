using Cogni.Abstractions.Services;
using Cogni.Contracts.Requests;
using Cogni.Contracts.Responses;
using Microsoft.AspNetCore.Mvc;
using Cogni.Models;
using Microsoft.AspNetCore.Authorization;
using System.Net.Mime;
using Cogni.Extensions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Cogni.Controllers
{
    [ApiController]
    [Route("[controller]/[action]")]
    public class UserController : ControllerBase
    {
        private readonly IUserService _userService;
        public UserController(IUserService service)
        {
            this._userService = service;
        }

        /// <summary>
        /// Используется при регистрации для проверки уникальности логина
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<bool>> ChekUser(string login)
        {
            return Ok(await _userService.ChekUser(login));
        }
        /// <summary>
        /// Создание нового пользователя
        /// </summary>
        /// <response code="200">Пользователь создан</response>
        /// <response code="404">Логин занят</response>
        [HttpPost]
        public async Task<ActionResult<AuthedUserModel>> CreateUser([FromBody] SignUpRequest request)
        {
            try
            {
                var user = await _userService.CreateUser(request);
                return Ok(user);
            }
            catch (DbUpdateException ex)
            {
                var msg = (ex.InnerException?.Message ?? ex.Message);
                if (msg.Contains("mbti_type", StringComparison.OrdinalIgnoreCase)) {
                    return BadRequest("Некорректный mbti!");
                }
            }
            catch (Exception ex) {
                if (ex.Message.Contains("exists", StringComparison.OrdinalIgnoreCase)) {
                    return BadRequest("Логин занят!");
                }
            }
            return StatusCode(500);
        }

        /// <summary>
        /// Вход пользователя в систему
        /// </summary>
        /// <response code="200">Пользователь найден, данные для входа верны</response>
        /// <response code="401">Неверный логин или пароль</response>
        [HttpPost]
        public async Task<ActionResult<AuthedUserModel>> LoginByEmail([FromBody] LoginRequest request)
        {
            var user = await _userService.Login(request.email, request.password);
            if (user == null) {
                return Unauthorized("Неверные данные для входа!");
            }
            return user;
        }

        /// <summary>
        /// Задает mbti тип пользователя
        /// </summary>
        /// <response code="200">Тип изменен</response>
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        [HttpPost]
        public async Task<ActionResult> SetTestResult([FromBody] SetTestResultRequest testRequest)
        {
            if (User.GetUserId() is not int id)
            {
                return Unauthorized();
            }
            // todo: VALIDATE REQUEST! IF EMPTY SEND, IT WILL SET TO DEFAULT!
            await _userService.SetMbtiType(id, testRequest.mbtiType.ToUpper());
            return Ok();
        }

        /// <summary>
        /// Меняет текущую аватарку на новую
        /// </summary>
        /// <remarks>Нужно в теле сообщения отправить файл(Key = Picture, multipart/form-data).  Поддерживаются форматы JPEG/JPG, PNG, GIF, BMP, TIFF, SVG, WebP, HEIF/HEIC, ICO, RAW. </remarks>
        [HttpPut]
        [Authorize]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult> ChangeAvatar([FromForm] ImageUploadRequest request)
        {
            if (User.GetUserId() is not int id)
            {
                return Unauthorized();
            }
            var ava = await _userService.ChangeAvatar(id, request.Picture);
            return Ok(ava);
        }

        /// <summary>
        /// Удаляет текущий аватар
        /// </summary>
        [Authorize]
        [HttpDelete]
        public async Task<ActionResult> RemoveAvatar()
        {
            if (User.GetUserId() is not int id) return Unauthorized();

            bool removed = await _userService.RemoveAvatar(id);
            if (!removed) return NotFound(new {
                error = "Активный аватар не найден"
            });

            return NoContent();
        }

        /// <summary>
        /// Меняет текущий баннер на новый
        /// </summary>
        /// <remarks>Нужно в теле сообщения отправить файл(Key = Picture, multipart/form-data). Поддерживаются форматы JPEG/JPG, PNG, GIF, BMP, TIFF, SVG, WebP, HEIF/HEIC, ICO, RAW.</remarks>
        [HttpPut]
        [Authorize]
        public async Task<ActionResult> ChangeBanner([FromForm] ImageUploadRequest request)
        {
            if (User.GetUserId() is not int id) return Unauthorized();

            
            var file = request.Picture;
            if (file == null || file.Length == 0) return BadRequest(new {
                error = "Необходимо загрузить непустой файл изображения."
            });

            // 10 МиБ
            const long maxFileSize = 10 * 1024 * 1024;

            if (file.Length > maxFileSize) return BadRequest(new {
                error = "Размер изображения не должен превышать 10 МБ."
            });

            var allowedContentTypes = new[] {
                "image/jpeg",
                "image/png",
                "image/webp"
            };

            if (!allowedContentTypes.Contains(file.ContentType)) return BadRequest(new {
                error = "Недопустимый формат изображения. Разрешены JPEG, PNG и WEBP."
            });

            var ban = await _userService.ChangeBanner(id, request.Picture);
            return Ok(ban);
        }

        /// <summary>
        /// Удаляет текущий баннер
        /// </summary>
        [Authorize]
        [HttpDelete]
        public async Task<ActionResult> RemoveBanner()
        {
            if (User.GetUserId() is not int id) return Unauthorized();

            bool removed = await _userService.RemoveBanner(id);
            if (!removed) return NotFound(new {
                error = "Пользователь не найден"
            });

            return NoContent();
        }

        /// <summary>
        /// Изменяет описание пользователя
        /// </summary>
        /// <response code="200">Описание изменено</response>
        /// <response code="500">Что-то пошло не так</response>
        [HttpPut]
        [Authorize]
        public async Task<ActionResult<bool>> ChangeDescription([FromBody] ChangeDescriptionRequest descRequest)
        {
            if (User.GetUserId() is not int id)
            {
                return Unauthorized();
            }
            var res = await _userService.ChangeDescription (id, descRequest.Description);
            if (res)
            {
                return Ok();
            }
            else
            {
                return StatusCode(500);
            }
        }
        /// <summary>
        /// Изменяет имя пользователя
        /// </summary>
        /// <response code="200">Имя изменено</response>
        /// <response code="500">Что-то пошло не так</response>
        [HttpPut]
        [Authorize]
        public async Task<ActionResult> ChangeName([FromBody] ChangeNameRequest name)
        {
            if (User.GetUserId() is not int id)
            {
                return Unauthorized();
            }
            var res = await _userService.ChangeName(id, name.Name, name.Surname);
            if (res)
            {
                return Ok();
            }
            else
            {
                return StatusCode(500);
            }
        }
        /// <summary>
        /// Изменяет пароль пользователя
        /// </summary>
        /// <response code="200">Пароль изменен</response>
        /// <response code="400">Старый пароль не совпадает</response>
        [HttpPut]
        [Authorize]
        public async Task<ActionResult> ChangePassword( [FromBody] ChangePasswordRequest pasRequest)
        {
            if (User.GetUserId() is not int id)
            {
                return Unauthorized();
            }
            var result = await _userService.ChangePassword(id, pasRequest.OldPassword, pasRequest.NewPassword);
            if (result){
                return Ok();
            }
            else
            {
                return BadRequest("Old password is invalid");
            }
            
        }
        /// <summary>
        /// Возвращает общедоступные данные пользователя по id
        /// </summary>
        /// <response code="200">Пользователь найден</response>
        /// <response code="404">Пользователь не найден</response>
        [HttpGet]
        [Authorize]
        public async Task<ActionResult<PublicUserModel>> GetUserById(int id)
        {
            if (User.GetUserId() is null)
            {
                return Unauthorized();
            }
            var user = await _userService.GetPublicUser(id);
            if (user == null) {
                return NotFound();
            }
            return Ok(user);
        }

        /// <summary>
        /// Возвращает случайные 25 пользователей
        /// </summary>
        /// <response code="200">Успешно</response>
        /// <remarks>startsFrom - скольких пользователей нужно пропустить(те которые уже были отправлены в предыдущих запросах), limit - скольких пользователей нужно отправить</remarks>
        [HttpPost]
        [Authorize]
        public async Task<ActionResult<List<FriendDto>>> GetRandomUsers(GetRandomUsersRequest request, [FromQuery] bool sortByCompatibility = false)
        {
            if (User.GetUserId() is not int id) return Unauthorized();
            return await _userService.GetRandomUsers(id, request.startsFrom, request.limit, sortByCompatibility);
        }

        /// <summary>
        /// Поиск пользователей по имени и типу
        /// </summary>
        /// <response code="200">Успешно</response>
        /// <remarks></remarks>
        [HttpPost]
        [Authorize]
        public async Task<ActionResult<List<FriendDto>>> SearchUserByNameAndMbti(SearchUserRequest request, [FromQuery] bool sortByCompatibility = false)
        {
            if (User.GetUserId() is not int id)
            {
                return Unauthorized();
            }
            return await _userService.SearchUserByNameAndType(id, request.Name, request.mbtiType, sortByCompatibility);
        }

        /// <summary>
        /// Получение нескольких пользователей по списку id
        /// </summary>
        /// <remarks></remarks>
        [HttpPost]
        public async Task<List<PublicUserModel>> GetUsersByIds(List<int> userIds)
        {
            return await _userService.GetUsersByIds(userIds);
        }
    }
}

// Починка свагги
public class ImageUploadRequest
{
    [Required]
    public IFormFile Picture { get; set; } = null!;
}