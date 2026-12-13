using System;
using JewelForge.Core;
using NUnit.Framework;

namespace JewelForge.Core.Tests
{
    public class GameStateMachineTests
    {
        [Test]
        public void StartsInNone()
        {
            Assert.AreEqual(GameState.None, new GameStateMachine().Current);
        }

        [Test]
        public void LegalTransition_UpdatesState_AndRaisesEvent()
        {
            var machine = new GameStateMachine();
            GameState? previous = null;
            GameState? current = null;
            machine.StateChanged += (p, c) =>
            {
                previous = p;
                current = c;
            };

            machine.TransitionTo(GameState.Initializing);

            Assert.AreEqual(GameState.Initializing, machine.Current);
            Assert.AreEqual(GameState.None, previous);
            Assert.AreEqual(GameState.Initializing, current);
        }

        [TestCase(GameState.Idle)]
        [TestCase(GameState.Resolving)]
        [TestCase(GameState.Won)]
        public void IllegalTransition_FromNone_Throws(GameState target)
        {
            var machine = new GameStateMachine();

            Assert.IsFalse(machine.CanTransitionTo(target));
            Assert.Throws<InvalidOperationException>(() => machine.TransitionTo(target));
            Assert.AreEqual(GameState.None, machine.Current);
        }

        [Test]
        public void Resolving_CannotRestartDirectly()
        {
            var machine = new GameStateMachine();
            machine.TransitionTo(GameState.Initializing);
            machine.TransitionTo(GameState.Idle);
            machine.TransitionTo(GameState.Resolving);

            Assert.IsFalse(machine.CanTransitionTo(GameState.Initializing));
            Assert.IsTrue(machine.CanTransitionTo(GameState.Idle));
            Assert.IsTrue(machine.CanTransitionTo(GameState.Won));
            Assert.IsTrue(machine.CanTransitionTo(GameState.Lost));
        }
    }
}
