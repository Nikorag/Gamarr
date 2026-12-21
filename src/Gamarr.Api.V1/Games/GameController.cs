using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.Datastore.Events;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Commands;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Validation;
using NzbDrone.Core.Validation.Paths;
using NzbDrone.SignalR;
using Sonarr.Http;
using Sonarr.Http.REST;
using Sonarr.Http.REST.Attributes;

namespace Gamarr.Api.V1.Games
{
    [V1ApiController("game")]
    public class GameController : RestControllerWithSignalR<GameResource, Game>,
                                  IHandle<GameUpdatedEvent>,
                                  IHandle<GameDeletedEvent>,
                                  IHandle<GameCoversUpdatedEvent>,
                                  IHandle<PlatformReleaseAddedEvent>,
                                  IHandle<PlatformReleaseUpdatedEvent>,
                                  IHandle<PlatformReleaseDeletedEvent>
    {
        private readonly IGameService _gameService;
        private readonly IAddGameService _addGameService;
        private readonly IGameResourceBuilder _resourceBuilder;
        private readonly IManageCommandQueue _commandQueueManager;
        private readonly QualityProfileExistsValidator _qualityProfileExistsValidator;
        private readonly RootFolderExistsValidator _rootFolderExistsValidator;

        public GameController(IBroadcastSignalRMessage signalRBroadcaster,
                              IGameService gameService,
                              IAddGameService addGameService,
                              IGameResourceBuilder resourceBuilder,
                              IManageCommandQueue commandQueueManager,
                              QualityProfileExistsValidator qualityProfileExistsValidator,
                              RootFolderExistsValidator rootFolderExistsValidator)
            : base(signalRBroadcaster)
        {
            _gameService = gameService;
            _addGameService = addGameService;
            _resourceBuilder = resourceBuilder;
            _commandQueueManager = commandQueueManager;
            _qualityProfileExistsValidator = qualityProfileExistsValidator;
            _rootFolderExistsValidator = rootFolderExistsValidator;
        }

        [HttpGet]
        [Produces("application/json")]
        public List<GameResource> GetGames(string platformId = null)
        {
            var resources = _resourceBuilder.Build(_gameService.GetAllGames());

            if (!string.IsNullOrWhiteSpace(platformId))
            {
                resources = resources.Where(g => g.PlatformReleases.Any(r => r.PlatformId == platformId)).ToList();
            }

            return resources;
        }

        protected override GameResource GetResourceById(int id)
        {
            return _resourceBuilder.Build(_gameService.GetGame(id));
        }

        [HttpGet("slug/{titleSlug}")]
        [Produces("application/json")]
        public ActionResult<GameResource> GetBySlug(string titleSlug)
        {
            var game = _gameService.FindByTitleSlug(titleSlug);

            return game == null ? NotFound() : _resourceBuilder.Build(game);
        }

        [HttpPost]
        [Consumes("application/json")]
        [Produces("application/json")]
        public ActionResult<GameResource> AddGame([FromBody] AddGameResource resource)
        {
            var validator = new InlineValidator<AddGameResource>();
            validator.RuleFor(r => r.Source).NotEmpty();
            validator.RuleFor(r => r.SourceId).NotEmpty();
            validator.RuleFor(r => r.Platforms).NotEmpty().WithMessage("Choose at least one platform");
            validator.RuleFor(r => r.QualityProfileId).ValidId().SetValidator(_qualityProfileExistsValidator);
            validator.RuleFor(r => r.RootFolderPath).NotEmpty().IsValidPath().SetValidator(_rootFolderExistsValidator);

            var validation = validator.Validate(resource);

            if (!validation.IsValid)
            {
                throw new ValidationException(validation.Errors);
            }

            var result = _addGameService.AddGame(resource.ToOptions());

            if (result.GameCreated)
            {
                _commandQueueManager.Push(new RefreshGameCommand(new List<int> { result.Game.Id }), trigger: CommandTrigger.Unspecified);
            }

            return Created(result.Game.Id);
        }

        [RestPutById]
        [Consumes("application/json")]
        [Produces("application/json")]
        public ActionResult<GameResource> UpdateGame([FromBody] GameResource resource)
        {
            var game = _gameService.GetGame(resource.Id);

            game.Monitored = resource.Monitored;
            game.Tags = resource.Tags ?? new HashSet<int>();

            _gameService.UpdateGame(game);

            return Accepted(game.Id);
        }

        [RestDeleteById]
        public void DeleteGame(int id, bool deleteFiles = false)
        {
            _gameService.DeleteGame(id, deleteFiles);
        }

        [NonAction]
        public void Handle(GameUpdatedEvent message) => BroadcastResourceChange(ModelAction.Updated, message.Game.Id);

        [NonAction]
        public void Handle(GameDeletedEvent message) => BroadcastResourceChange(ModelAction.Deleted, message.Game.Id);

        [NonAction]
        public void Handle(GameCoversUpdatedEvent message)
        {
            if (message.Updated)
            {
                BroadcastResourceChange(ModelAction.Updated, message.Game.Id);
            }
        }

        [NonAction]
        public void Handle(PlatformReleaseAddedEvent message) => BroadcastGame(message.PlatformRelease.GameId);

        [NonAction]
        public void Handle(PlatformReleaseUpdatedEvent message) => BroadcastGame(message.PlatformRelease.GameId);

        [NonAction]
        public void Handle(PlatformReleaseDeletedEvent message) => BroadcastGame(message.PlatformRelease.GameId);

        private void BroadcastGame(int gameId)
        {
            if (_gameService.GetGames(new[] { gameId }).Any())
            {
                BroadcastResourceChange(ModelAction.Updated, gameId);
            }
        }
    }
}
