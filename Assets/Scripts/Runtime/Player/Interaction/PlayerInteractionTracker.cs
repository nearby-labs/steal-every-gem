#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Player.Interaction
{
    /// <summary>
    /// Deterministic per-player target tracker with a small loss-of-raycast grace period. It stores the latest context so
    /// interaction remains stable when high-frequency physics rays flicker on dense geometry.
    /// </summary>
    public sealed class PlayerInteractionTracker
    {
        private readonly int _playerIndex;
        private IInteractionTarget? _currentTarget;
        private PlayerInteractionContext _currentContext;
        private string _currentTargetId = string.Empty;
        private double _lastSeenTime = double.NegativeInfinity;
        private bool _hasContext;

        public PlayerInteractionTracker(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= GameplayConstraints.MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex));
            }

            _playerIndex = playerIndex;
        }

        public IInteractionTarget? CurrentTarget => _currentTarget;

        public string CurrentTargetId => _currentTargetId;

        public bool HasContext => _hasContext;

        public PlayerInteractionContext CurrentContext => _currentContext;

        public bool Update(in InteractionScanResult scan, ToolId activeTool, double now, double targetGraceSeconds, out string previousTargetId)
        {
            previousTargetId = _currentTargetId;
            bool changed = false;
            if (scan.HasTarget)
            {
                IInteractionTarget target = scan.Target!;
                string targetId = target.InteractionId ?? string.Empty;
                if (!ReferenceEquals(target, _currentTarget) || !string.Equals(targetId, _currentTargetId, StringComparison.Ordinal))
                {
                    _currentTarget = target;
                    _currentTargetId = targetId;
                    changed = true;
                }

                _currentContext = new PlayerInteractionContext(_playerIndex, activeTool, scan.Point, scan.Normal, scan.Distance);
                _hasContext = true;
                _lastSeenTime = now;
            }
            else if (_currentTarget != null)
            {
                if (now - _lastSeenTime > targetGraceSeconds)
                {
                    _currentTarget = null;
                    _currentTargetId = string.Empty;
                    _hasContext = false;
                    changed = previousTargetId.Length != 0;
                }
            }

            return changed;
        }

        public InteractionAvailability EvaluateCurrent()
        {
            if (_currentTarget == null || !_hasContext)
            {
                return InteractionAvailability.Unavailable("No target");
            }

            return _currentTarget.Evaluate(_currentContext);
        }

        public string GetPrompt()
        {
            return _currentTarget == null || !_hasContext ? string.Empty : _currentTarget.GetPrompt(_currentContext) ?? string.Empty;
        }

        public InteractionResult Interact()
        {
            if (_currentTarget == null || !_hasContext)
            {
                return InteractionResult.Ignored;
            }

            InteractionAvailability availability = _currentTarget.Evaluate(_currentContext);
            if (!availability.CanInteract)
            {
                return new InteractionResult(false, true, availability.UnavailableReason);
            }

            return _currentTarget.Interact(_currentContext);
        }

        public void Clear()
        {
            _currentTarget = null;
            _currentTargetId = string.Empty;
            _currentContext = default;
            _hasContext = false;
            _lastSeenTime = double.NegativeInfinity;
        }
    }
}
