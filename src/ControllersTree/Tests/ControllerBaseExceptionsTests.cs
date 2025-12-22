using System;
using System.Collections.Generic;
using NUnit.Framework;
using Playtika.Controllers;

namespace UnitTests.Controllers
{
    [TestFixture]
    public class ControllerBaseExceptionsTests
    {
        private List<Exception> _raisedExceptions;
        private List<Exception> _exceptionList;

        [SetUp]
        public void SetUp()
        {
            _raisedExceptions = new List<Exception>();
            _exceptionList = new List<Exception>();
            ControllerBase.UnobservedDisposeException += _raisedExceptions.Add;
        }

        [TearDown]
        public void TearDown()
        {
            ControllerBase.UnobservedDisposeException -= _raisedExceptions.Add;
        }

        [Test]
        public void ExecuteAndCollect_ActionDoesNotThrow_ListEmptyAndNoEventRaised()
        {
            // Act
            ControllerBase.ExecuteAndCollectExceptions(_exceptionList, () => { });

            // Assert
            Assert.IsEmpty(_exceptionList);
            Assert.IsEmpty(_raisedExceptions);
        }

        [Test]
        public void ExecuteAndCollect_PlainException_AddedToListAndRaised()
        {
            var ex = new TestControllersException("plain");

            // Act
            ControllerBase.ExecuteAndCollectExceptions(_exceptionList, () => throw ex);

            // Assert
            Assert.AreEqual(1, _exceptionList.Count);
            Assert.AreSame(ex, _exceptionList[0]);
            Assert.AreEqual(1, _raisedExceptions.Count);
            Assert.AreSame(ex, _raisedExceptions[0]);
        }

        [Test]
        public void ExecuteAndCollect_AggregateException_LeavesAddedAndEachRaised()
        {
            var leaf1 = new TestControllersException("leaf1");
            var leaf2 = new TestControllersException("leaf2");

            // Act
            ControllerBase.ExecuteAndCollectExceptions(_exceptionList,
                () => throw new AggregateException(leaf1, leaf2));

            // Assert
            Assert.AreEqual(2, _exceptionList.Count);
            Assert.AreSame(leaf1, _exceptionList[0]);
            Assert.AreSame(leaf2, _exceptionList[1]);

            Assert.AreEqual(2, _raisedExceptions.Count);
            Assert.AreSame(leaf1, _raisedExceptions[0]);
            Assert.AreSame(leaf2, _raisedExceptions[1]);
        }

        [Test]
        public void ExecuteAndCollect_ControllerDisposeAggregate_LeavesAddedButNotReRaised()
        {
            var leaf1 = new TestControllersException("leaf1");
            var leaf2 = new TestControllersException("leaf2");

            // Act
            ControllerBase.ExecuteAndCollectExceptions(_exceptionList,
                () => throw new ControllerDisposeAggregateException(new Exception[] { leaf1, leaf2 }));

            // Assert
            Assert.AreEqual(2, _exceptionList.Count);
            Assert.AreSame(leaf1, _exceptionList[0]);
            Assert.AreSame(leaf2, _exceptionList[1]);

            Assert.IsEmpty(_raisedExceptions, "Already-raised leaves should not be raised again");
        }

        [Test]
        public void ExecuteAndCollect_NestedAggregateExceptions_RecursivelyFlattened()
        {
            var leaf1 = new TestControllersException("leaf1");
            var leaf2 = new TestControllersException("leaf2");
            var leaf3 = new TestControllersException("leaf3");

            var innerAggregate = new AggregateException(leaf1, leaf2);

            // Act
            ControllerBase.ExecuteAndCollectExceptions(_exceptionList,
                () => throw new AggregateException(innerAggregate, leaf3));

            // Assert — all 3 leaves flattened
            Assert.AreEqual(3, _exceptionList.Count);
            Assert.AreSame(leaf1, _exceptionList[0]);
            Assert.AreSame(leaf2, _exceptionList[1]);
            Assert.AreSame(leaf3, _exceptionList[2]);

            // Assert — all 3 raised
            Assert.AreEqual(3, _raisedExceptions.Count);
        }

        [Test]
        public void ExecuteAndCollect_AggregateContainingControllerDisposeAggregate_InnerLeavesNotReRaised()
        {
            var alreadyRaisedLeaf = new TestControllersException("already-raised");
            var newLeaf = new TestControllersException("new");

            var innerDispose = new ControllerDisposeAggregateException(new Exception[] { alreadyRaisedLeaf });

            // Act — outer is plain AggregateException wrapping a ControllerDisposeAggregate + a new leaf
            ControllerBase.ExecuteAndCollectExceptions(_exceptionList,
                () => throw new AggregateException(innerDispose, newLeaf));

            // Assert — both leaves collected
            Assert.AreEqual(2, _exceptionList.Count);
            Assert.AreSame(alreadyRaisedLeaf, _exceptionList[0]);
            Assert.AreSame(newLeaf, _exceptionList[1]);

            // Assert — only the new leaf raised, not the already-raised one
            Assert.AreEqual(1, _raisedExceptions.Count);
            Assert.AreSame(newLeaf, _raisedExceptions[0]);
        }

        [Test]
        public void ExecuteAndCollect_MultipleCalls_AccumulatesInSameList()
        {
            var ex1 = new TestControllersException("first");
            var ex2 = new TestControllersException("second");

            // Act
            ControllerBase.ExecuteAndCollectExceptions(_exceptionList, () => throw ex1);
            ControllerBase.ExecuteAndCollectExceptions(_exceptionList, () => { });
            ControllerBase.ExecuteAndCollectExceptions(_exceptionList, () => throw ex2);

            // Assert
            Assert.AreEqual(2, _exceptionList.Count);
            Assert.AreSame(ex1, _exceptionList[0]);
            Assert.AreSame(ex2, _exceptionList[1]);

            Assert.AreEqual(2, _raisedExceptions.Count);
        }

        [Test]
        public void ExecuteAndCollect_NoHandler_DoesNotThrow()
        {
            // Arrange — remove the handler set up in SetUp
            ControllerBase.UnobservedDisposeException -= _raisedExceptions.Add;

            var ex = new TestControllersException("no-handler");

            // Act / Assert — should not throw even with no subscribers
            Assert.DoesNotThrow(() =>
                ControllerBase.ExecuteAndCollectExceptions(_exceptionList, () => throw ex));

            Assert.AreEqual(1, _exceptionList.Count);
            Assert.AreSame(ex, _exceptionList[0]);

            // Re-subscribe so TearDown doesn't fail
            ControllerBase.UnobservedDisposeException += _raisedExceptions.Add;
        }

        [Test]
        public void ExecuteAndCollect_DeeplyNestedMixed_OnlyNewLeavesRaised()
        {
            // 3 levels: AggregateException → ControllerDisposeAggregate → AggregateException → leaf
            var deepLeaf = new TestControllersException("deep");
            var alreadyRaisedLeaf = new TestControllersException("already-raised");
            var topLeaf = new TestControllersException("top");

            var deepAggregate = new AggregateException(deepLeaf);
            var midDispose =
                new ControllerDisposeAggregateException(new Exception[] { alreadyRaisedLeaf, deepAggregate });

            // Act
            ControllerBase.ExecuteAndCollectExceptions(_exceptionList,
                () => throw new AggregateException(midDispose, topLeaf));

            // Assert — all 3 leaves collected
            Assert.AreEqual(3, _exceptionList.Count);
            Assert.AreSame(alreadyRaisedLeaf, _exceptionList[0]);
            Assert.AreSame(deepLeaf, _exceptionList[1]);
            Assert.AreSame(topLeaf, _exceptionList[2]);

            // Assert — alreadyRaisedLeaf not re-raised (from ControllerDisposeAggregate)
            //          deepLeaf IS raised (nested AggregateException inside ControllerDisposeAggregate gets its own alreadyRaised check)
            //          topLeaf IS raised (from outer plain AggregateException)
            Assert.AreEqual(2, _raisedExceptions.Count);
            Assert.AreSame(deepLeaf, _raisedExceptions[0]);
            Assert.AreSame(topLeaf, _raisedExceptions[1]);
        }
    }
}