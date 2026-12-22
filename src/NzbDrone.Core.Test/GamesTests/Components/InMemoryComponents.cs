using System.Collections.Generic;
using System.Linq;
using Moq;
using NLog;
using NzbDrone.Core.Games.Components;
using NzbDrone.Test.Common.AutoMoq;

namespace NzbDrone.Core.Test.GamesTests.Components
{
    // The real component service and resolver over components held in a list, for fixtures that import, match
    // or track downloads and so need components to exist.
    public static class InMemoryComponents
    {
        public static List<GameComponent> UseInMemoryComponents(this AutoMoqer mocker)
        {
            var components = new List<GameComponent>();
            var repository = mocker.GetMock<IGameComponentRepository>();

            void Add(GameComponent component)
            {
                component.Id = components.Select(c => c.Id).DefaultIfEmpty(0).Max() + 1;
                components.Add(component);
            }

            repository.Setup(r => r.GetByPlatformReleaseId(It.IsAny<int>())).Returns<int>(id => components.Where(c => c.PlatformReleaseId == id).ToList());
            repository.Setup(r => r.GetByGameId(It.IsAny<int>())).Returns<int>(id => components.Where(c => c.GameId == id).ToList());
            repository.Setup(r => r.All()).Returns(() => components.ToList());
            repository.Setup(r => r.Get(It.IsAny<int>())).Returns<int>(id => components.Single(c => c.Id == id));
            repository.Setup(r => r.Get(It.IsAny<IEnumerable<int>>())).Returns<IEnumerable<int>>(ids => components.Where(c => ids.Contains(c.Id)).ToList());
            repository.Setup(r => r.GetNonBaseIds()).Returns(() => components.Where(c => !c.IsBase).Select(c => c.Id).ToHashSet());
            repository.Setup(r => r.Insert(It.IsAny<GameComponent>())).Returns<GameComponent>(c =>
            {
                Add(c);
                return c;
            });
            repository.Setup(r => r.InsertMany(It.IsAny<IList<GameComponent>>())).Callback<IList<GameComponent>>(list => list.ToList().ForEach(Add));
            repository.Setup(r => r.Delete(It.IsAny<GameComponent>())).Callback<GameComponent>(c => components.Remove(c));
            repository.Setup(r => r.DeleteMany(It.IsAny<List<GameComponent>>())).Callback<List<GameComponent>>(list => components.RemoveAll(list.Contains));

            var service = new GameComponentService(repository.Object, LogManager.GetCurrentClassLogger());

            mocker.SetConstant<IGameComponentService>(service);
            mocker.SetConstant<IGameComponentResolver>(new GameComponentResolver(service));

            return components;
        }
    }
}
