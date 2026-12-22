using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Games.Components
{
    public interface IGameComponentService
    {
        GameComponent Get(int id);
        List<GameComponent> Get(IEnumerable<int> ids);
        List<GameComponent> GetByGameId(int gameId);
        List<GameComponent> GetByPlatformReleaseId(int platformReleaseId);

        // The platform release's base component, added if it has none yet.
        GameComponent GetBase(PlatformRelease release);

        // The component for an update version, added (monitored like the newest update) if it is new.
        GameComponent GetOrAddUpdate(PlatformRelease release, string version);

        // A DLC found in the library that the metadata source doesn't list, kept under its own name.
        GameComponent GetOrAddLocalDlc(PlatformRelease release, string title);
        void SetMonitored(IEnumerable<int> ids, bool monitored);

        // The files that are the base game: not an update's or a DLC's.
        List<GameFile> BaseFiles(IEnumerable<GameFile> files);
        void Delete(GameComponent component);

        // Adds DLC a metadata source lists for the release's platform and renames DLC it renamed. DLC the source
        // stops listing is kept: sources drop and restore entries, and the user may hold its files.
        List<GameComponent> SyncDlc(PlatformRelease release, IEnumerable<GameMetadataDlc> dlcs, string source);
    }

    public class GameComponentService : IGameComponentService,
                                        IHandle<PlatformReleaseAddedEvent>,
                                        IHandle<PlatformReleaseUpdatedEvent>,
                                        IHandle<PlatformReleaseDeletedEvent>,
                                        IHandle<GameDeletedEvent>
    {
        private readonly IGameComponentRepository _repository;
        private readonly Logger _logger;

        public GameComponentService(IGameComponentRepository repository, Logger logger)
        {
            _repository = repository;
            _logger = logger;
        }

        public GameComponent Get(int id) => _repository.Get(id);

        public List<GameComponent> Get(IEnumerable<int> ids) => _repository.Get(ids).ToList();

        public List<GameComponent> GetByGameId(int gameId) => _repository.GetByGameId(gameId);

        public List<GameComponent> GetByPlatformReleaseId(int platformReleaseId) => _repository.GetByPlatformReleaseId(platformReleaseId);

        public GameComponent GetBase(PlatformRelease release)
        {
            var existing = _repository.GetByPlatformReleaseId(release.Id).FirstOrDefault(c => c.IsBase);

            return existing ?? _repository.Insert(new GameComponent
            {
                GameId = release.GameId,
                PlatformReleaseId = release.Id,
                Type = GameComponentType.Base,
                Key = GameComponent.BaseKey,
                Monitored = release.Monitored,
                Added = DateTime.UtcNow
            });
        }

        public GameComponent GetOrAddUpdate(PlatformRelease release, string version)
        {
            var key = UpdateVersion.Normalize(version);
            var components = _repository.GetByPlatformReleaseId(release.Id);
            var existing = components.FirstOrDefault(c => c.Type == GameComponentType.Update && c.Key == key);

            if (existing != null)
            {
                return existing;
            }

            _logger.Debug("Adding update {0} to {1}", key, release);

            return _repository.Insert(new GameComponent
            {
                GameId = release.GameId,
                PlatformReleaseId = release.Id,
                Type = GameComponentType.Update,
                Key = key,
                Title = $"Update {key}",
                Monitored = release.MonitorUpdates,
                Added = DateTime.UtcNow
            });
        }

        public List<GameFile> BaseFiles(IEnumerable<GameFile> files)
        {
            var list = files.ToList();

            if (list.All(f => f.ComponentId == null))
            {
                return list;
            }

            var nonBase = _repository.GetNonBaseIds();

            return list.Where(f => f.ComponentId == null || !nonBase.Contains(f.ComponentId.Value)).ToList();
        }

        public GameComponent GetOrAddLocalDlc(PlatformRelease release, string title)
        {
            var key = $"local:{GameTitleNormalizer.Clean(title)}";
            var existing = _repository.GetByPlatformReleaseId(release.Id).FirstOrDefault(c => c.Key == key);

            return existing ?? _repository.Insert(new GameComponent
            {
                GameId = release.GameId,
                PlatformReleaseId = release.Id,
                Type = GameComponentType.Dlc,
                Key = key,
                Title = title,
                Monitored = false,
                Added = DateTime.UtcNow
            });
        }

        public void SetMonitored(IEnumerable<int> ids, bool monitored)
        {
            var components = _repository.Get(ids).ToList();

            foreach (var component in components)
            {
                component.Monitored = monitored;
            }

            _repository.SetFields(components, c => c.Monitored);
        }

        public void Delete(GameComponent component)
        {
            _repository.Delete(component);
        }

        public List<GameComponent> SyncDlc(PlatformRelease release, IEnumerable<GameMetadataDlc> dlcs, string source)
        {
            var existing = _repository.GetByPlatformReleaseId(release.Id).Where(c => c.Type == GameComponentType.Dlc).ToDictionary(c => c.Key);
            var added = new List<GameComponent>();
            var renamed = new List<GameComponent>();

            // A DLC that lists no platform is taken to be on every platform the game is.
            foreach (var dlc in dlcs.Where(d => d.PlatformIds.Empty() || d.PlatformIds.Contains(release.PlatformId)))
            {
                var key = $"{source}:{dlc.SourceId}";

                if (existing.TryGetValue(key, out var component))
                {
                    if (component.Title != dlc.Title && dlc.Title.IsNotNullOrWhiteSpace())
                    {
                        component.Title = dlc.Title;
                        renamed.Add(component);
                    }

                    continue;
                }

                var newComponent = new GameComponent
                {
                    GameId = release.GameId,
                    PlatformReleaseId = release.Id,
                    Type = GameComponentType.Dlc,
                    Key = key,
                    Title = dlc.Title,
                    Monitored = false,
                    Added = DateTime.UtcNow
                };

                newComponent.ExternalIds[source] = dlc.SourceId;
                existing[key] = newComponent;
                added.Add(newComponent);
            }

            if (added.Any())
            {
                _logger.Info("Found {0} DLC for {1}", added.Count, release);
                _repository.InsertMany(added);
            }

            if (renamed.Any())
            {
                _repository.SetFields(renamed, c => c.Title);
            }

            return added;
        }

        public void Handle(PlatformReleaseAddedEvent message)
        {
            GetBase(message.PlatformRelease);
        }

        // The base component is monitored when its platform release is.
        public void Handle(PlatformReleaseUpdatedEvent message)
        {
            var release = message.PlatformRelease;
            var baseComponent = _repository.GetByPlatformReleaseId(release.Id).FirstOrDefault(c => c.IsBase);

            if (baseComponent != null && baseComponent.Monitored != release.Monitored)
            {
                baseComponent.Monitored = release.Monitored;
                _repository.SetFields(baseComponent, c => c.Monitored);
            }
        }

        public void Handle(PlatformReleaseDeletedEvent message)
        {
            _repository.DeleteMany(_repository.GetByPlatformReleaseId(message.PlatformRelease.Id));
        }

        public void Handle(GameDeletedEvent message)
        {
            _repository.DeleteMany(_repository.GetByGameId(message.Game.Id));
        }
    }
}
