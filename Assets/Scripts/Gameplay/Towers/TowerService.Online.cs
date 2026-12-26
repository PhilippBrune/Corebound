using System;
using System.Collections.Generic;
using System.Text;
using Heartforge.Gameplay.Coop.Online;
using Heartforge.Input;
using Unity.Collections;
using UnityEngine;

namespace Heartforge.Gameplay.Towers
{
    // COOP_ONLINE step 5: the host owns every tower. It publishes a board - its stage, then "id:level"
    // per slot, then "|" and its built list (which carries towers over to the next stage's slots and
    // sets how many pads that stage opens) - and every client's slots take the board. A client's towers
    // never fire: they find no enemies of their own, and the host's copies' shots are drawn there.
    // A client building or upgrading pays from its own Scrap and asks the host, which refunds what it
    // cannot place (someone else took the slot a moment earlier).
    // A tower the boss's surge shut down is marked ":off"; a friend beside its copy restarts it with
    // Interact, through the host.
    // A request still waiting when its stage is over (on the host or here) is refunded.
    public sealed partial class TowerService
    {
        private const float BoardSeconds = 0.25f;
        private const float RestartReach = 1.8f;

        // Long enough to bridge two board ticks; renewed while the host's tower stays offline.
        private const float MirroredOfflineSeconds = 1f;
        private RemoteRestart _remoteRestart;

        private readonly List<(int Slot, string TowerId, int Cost, bool Upgrade, int Stage)> _netRequests = new List<(int, string, int, bool, int)>();
        private float _nextBoardTick;
        private string _publishedBoard;

        private int BoardStage => _waveManager != null ? _waveManager.StageIndex : 1;

        private void UnregisterRemoteRestart()
        {
            if (_remoteRestart != null)
            {
                InteractRouter.Unregister(_remoteRestart);
                _remoteRestart = null;
            }
        }

        private void RequestFromHost(int slotIndex, string towerId, int cost, bool upgrade)
        {
            _netRequests.Add((slotIndex, towerId ?? string.Empty, cost, upgrade, BoardStage));
        }

        private void TickOnline()
        {
            if (!NetSession.IsRunning || Time.unscaledTime < _nextBoardTick)
            {
                return;
            }

            _nextBoardTick = Time.unscaledTime + BoardSeconds;

            if (NetSession.IsHost)
            {
                var board = DescribeBoard();

                if (board != _publishedBoard && NetAvatar.Local != null)
                {
                    _publishedBoard = board;
                    NetAvatar.Local.SetTowerBoard(board);
                }

                return;
            }

            if (_remoteRestart == null)
            {
                _remoteRestart = new RemoteRestart(this);
                InteractRouter.Register(_remoteRestart);
            }

            var host = NetAvatar.Host;
            var hostBoard = host != null ? host.TowerBoard : string.Empty;
            var hash = hostBoard.IndexOf('#');

            if (hash <= 0 || !int.TryParse(hostBoard.Substring(0, hash), out var hostStage))
            {
                return;
            }

            SendOrRefundRequests(hostStage);

            if (hostStage == BoardStage)
            {
                FollowBoard(hostBoard.Substring(hash + 1));
            }
        }

        // A request goes out once the host's board shows its stage; one whose stage is over on either
        // side would land on another stage's slots, so its Scrap comes back instead.
        private void SendOrRefundRequests(int hostStage)
        {
            for (var index = _netRequests.Count - 1; index >= 0; index--)
            {
                var request = _netRequests[index];

                if (request.Stage == hostStage && request.Stage == BoardStage)
                {
                    NetAvatar.Local?.RequestTowerRpc(request.Slot, new FixedString32Bytes(request.TowerId), request.Cost, request.Upgrade);
                }
                else if (request.Stage < hostStage || request.Stage != BoardStage)
                {
                    RefundPurchase(request.Cost);
                    Debug.Log("[Net] tower request of stage " + request.Stage + " refunded (" + request.Cost + " Scrap), the host is on stage " + hostStage);
                }
                else
                {
                    continue;
                }

                _netRequests.RemoveAt(index);
            }
        }

        private string DescribeBoard()
        {
            var text = new StringBuilder().Append(BoardStage).Append('#');

            for (var index = 0; index < _runtimeSlots.Count; index++)
            {
                var tower = _runtimeSlots[index].Occupant;

                if (index > 0)
                {
                    text.Append(',');
                }

                if (tower != null && tower.Data != null)
                {
                    text.Append(tower.Data.TowerId).Append(':').Append(tower.CurrentUpgradeLevel).Append(tower.IsRestartable ? ":surge" : tower.IsOffline ? ":off" : string.Empty);
                }
            }

            text.Append('|');

            for (var index = 0; index < _builtTowerIds.Count; index++)
            {
                text.Append(index > 0 ? "," : string.Empty).Append(_builtTowerIds[index]).Append(':')
                    .Append(index < _builtTowerUpgradeLevels.Count ? _builtTowerUpgradeLevels[index] : 0);
            }

            return text.ToString();
        }

        private void FollowBoard(string board)
        {
            var parts = board.Split('|');
            var slots = parts[0].Split(',');
            var changed = false;

            for (var index = 0; index < _runtimeSlots.Count; index++)
            {
                ParseBoardEntry(index < slots.Length ? slots[index] : string.Empty, out var towerId, out var level, out var offline, out var restartable);
                var slot = _runtimeSlots[index];
                var occupant = slot.Occupant;
                var matches = occupant != null
                    ? occupant.Data != null && occupant.Data.TowerId == towerId && occupant.CurrentUpgradeLevel == level
                    : towerId.Length == 0;

                if (matches)
                {
                    if (occupant != null)
                    {
                        MirrorOffline(occupant, offline, restartable);
                    }

                    continue;
                }

                if (occupant != null)
                {
                    _runtimeTowers.Remove(occupant);
                    // Destroy is deferred; hidden now so nothing finds it this frame.
                    occupant.gameObject.SetActive(false);
                    Destroy(occupant.gameObject);
                    slot.AssignTower(null);
                }

                var towerData = towerId.Length > 0 && _towerCatalog != null ? _towerCatalog.FindById(towerId) : null;

                if (towerData != null)
                {
                    SpawnTowerAtSlot(index, towerData, false, level);
                }

                changed = true;
            }

            if (!changed)
            {
                return;
            }

            _builtTowerIds.Clear();
            _builtTowerUpgradeLevels.Clear();

            foreach (var entry in parts.Length > 1 ? parts[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>())
            {
                ParseBoardEntry(entry, out var towerId, out var level, out _, out _);
                _builtTowerIds.Add(towerId);
                _builtTowerUpgradeLevels.Add(level);
            }

            SaveBuiltTowerState();
            UpdateSlotVisuals();
            TowersChanged?.Invoke();
        }

        // "id:level", "id:level:off" (a Saboteur, runs out on its own) or "id:level:surge" (Interact restarts it).
        private static void ParseBoardEntry(string entry, out string towerId, out int level, out bool offline, out bool restartable)
        {
            var parts = entry.Split(':');
            towerId = parts[0];
            level = parts.Length > 1 && int.TryParse(parts[1], out var parsed) ? parsed : 0;
            restartable = parts.Length > 2 && parts[2] == "surge";
            offline = restartable || (parts.Length > 2 && parts[2] == "off");
        }

        private static void MirrorOffline(TowerRuntimeController tower, bool offline, bool restartable)
        {
            if (offline)
            {
                tower.TakeOffline(MirroredOfflineSeconds, restartable);
            }
            else if (tower.IsOffline)
            {
                tower.Restart();
            }
        }

        // The mirrored tower Interact can restart that is nearest this player, within reach; -1 for none.
        private int NearestOfflineSlot()
        {
            var best = -1;
            var bestDistance = RestartReach * RestartReach;

            for (var index = 0; _playerTarget != null && index < _runtimeSlots.Count; index++)
            {
                var tower = _runtimeSlots[index].Occupant;
                var distance = tower != null ? ((Vector2)tower.transform.position - (Vector2)_playerTarget.position).sqrMagnitude : float.MaxValue;

                if (tower != null && tower.IsRestartable && distance <= bestDistance)
                {
                    best = index;
                    bestDistance = distance;
                }
            }

            return best;
        }

        // Interact beside a tower the boss shut down asks the host to restart it (on the host the boss
        // runner itself handles the press).
        private sealed class RemoteRestart : IInteractHandler
        {
            private readonly TowerService _towers;

            public RemoteRestart(TowerService towers)
            {
                _towers = towers;
            }

            public InteractPriority InteractPriority => InteractPriority.TowerRestart;

            public bool CanHandleInteract => _towers != null && NetSession.IsFollower && _towers.NearestOfflineSlot() >= 0;

            public void HandleInteract()
            {
                var slot = _towers != null ? _towers.NearestOfflineSlot() : -1;

                if (slot >= 0 && NetAvatar.Local != null)
                {
                    NetAvatar.Local.RequestTowerRestartRpc(slot);
                }
            }
        }

        // Host: a client's build. A kit tower (cost 0) goes to the free slot nearest the one asked for.
        public bool BuildForClient(int slotIndex, string towerId, bool isKit)
        {
            var towerData = _towerCatalog != null ? _towerCatalog.FindById(towerId) : null;

            if (towerData == null || slotIndex < 0 || slotIndex >= _runtimeSlots.Count)
            {
                return false;
            }

            if (_runtimeSlots[slotIndex].HasTower)
            {
                if (!isKit)
                {
                    return false;
                }

                slotIndex = NearestFreeSlot(_runtimeSlots[slotIndex].Position);

                if (slotIndex < 0)
                {
                    return false;
                }
            }

            SpawnTowerAtSlot(slotIndex, towerData, true, 0);
            return true;
        }

        // Host: a client's upgrade of the tower in that slot.
        public bool UpgradeForClient(int slotIndex)
        {
            var tower = GetSlotOccupant(slotIndex);

            if (tower == null || !tower.CanUpgrade || !tower.TryUpgrade())
            {
                return false;
            }

            if (tower.BuiltIndex >= 0 && tower.BuiltIndex < _builtTowerUpgradeLevels.Count)
            {
                _builtTowerUpgradeLevels[tower.BuiltIndex] = tower.CurrentUpgradeLevel;
                SaveBuiltTowerState();
            }

            UpdateSlotVisuals();
            TowersChanged?.Invoke();
            return true;
        }

        // A client: what the host could not place comes back.
        public void RefundFromHost(int amount)
        {
            if (amount > 0)
            {
                RefundPurchase(amount);
            }
        }
    }
}
