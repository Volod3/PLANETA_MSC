// Заглушки замість WreckMP_Ref.dll.
// Мод більше НЕ залежить від WreckMP_Ref: усі виклики "мережі" тут нічого не роблять,
// MpOn() завжди false, тож Planeta працює як одиночний мод. Мопедом у мультиплеєрі
// займається сам WreckMP (синхронізує об'єкти без жодного API з боку мода).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NoNet
{
	public enum GameScene { Game }

	public class GameEventReader { public ulong Sender; }

	public class Player { }

	public class GameEvent
	{
		public GameEvent(string name, Action<GameEventReader> cb, GameScene scene) { }
		public void Unregister() { }
		public void SendEmpty(ulong target, bool reliable) { }
	}

	public static class WreckMPGlobals
	{
		public static bool IsMultiplayerSession { get { return false; } }
		public static ulong UserID { get { return 0UL; } }
		public static bool IsHost { get { return true; } }
		public static ulong HostID { get { return 0UL; } }
		public static Dictionary<ulong, Player> Players { get { return new Dictionary<ulong, Player>(); } }
		public static void OnMemberReady(Action<ulong> a) { }
		public static void OnMemberExit(Action<ulong> a) { }
	}

	public static class NetRigidbodyManager
	{
		public static void RequestOwnership(Rigidbody rb) { }
	}

	public class NetVehicleDriverPivots
	{
		public Transform ThrottlePedal, BrakePedal, ClutchPedal, SteeringWheel, GearStick, DriverParent;
	}

	public class NetVehicle
	{
		private readonly NetVehicleDriverPivots pivots = new NetVehicleDriverPivots();
		public NetVehicle(Transform root) { }
		public NetVehicleDriverPivots DriverPivots { get { return pivots; } }
		public bool DriverSeatTaken { get { return false; } }
		public ulong Driver { get { return 0UL; } }
		public ulong Owner { get { return 0UL; } }
		public void SendEnterDrivingMode() { }
		public void SendExitDrivingMode() { }
	}
}
