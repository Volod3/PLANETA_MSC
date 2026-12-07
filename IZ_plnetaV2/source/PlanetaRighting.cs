using System;
using System.Reflection;
using HutongGames.PlayMaker;
using MSCLoader;
using UnityEngine;

namespace Planeta
{
	// Піднімання мопеда після падіння.
	//
	// Що робить:
	//  1) Слідкує за нахилом мопеда. Якщо він лежить (нахил > FallAngle) і майже не рухається довше за FallHold -
	//     вважає, що ти впав, і починає ставити його на колеса.
	//  2) На час підйому ВИМИКАЄ Drivetrain і обнуляє момент на колесах. Інакше, якщо лишилась увімкнена 1-ша
	//     передача, двигун тягне колесо/зчеплення і мопед не може піднятись або одразу падає знову.
	//  3) Піднімає плавно: кутова швидкість веде мопед до вертикалі (yaw зберігається), трохи підкидає вгору,
	//     щоб кермо/бік не вгризались у землю. Rigidbody НЕ робиться kinematic (це ламало Jonnez - тряска).
	//  4) Після підйому ~2 с тримає мопед стабільним: гасить розгойдування і плавно повертає потужність
	//     (м'який старт на 1-й передачі), щоб він не перекинувся одразу вдруге.
	//
	// Усе, що стосується Drivetrain / FSM, робиться через рефлексію - компонент не залежить від типів гри.
	public class PlanetaRighting : MonoBehaviour
	{
		// ======================= НАЛАШТУВАННЯ (крутити тут) =======================
		private const float FallAngle = 62f;        // градуси: більший нахил від вертикалі = мопед лежить
		private const float StandAngle = 40f;       // нижче цього нахилу лічильник "лежить" скидається
		private const float FallHold = 0.8f;        // с: скільки лежить без водія, перш ніж підняти
		private const float FallHoldRider = 1.8f;   // с: те саме, якщо гравець ще "на" мопеді (дати анімації падіння завершитись)
		private const float SlowSpeed = 3.0f;       // м/с: швидше за це - мопед ще ковзає після аварії, чекаємо
		private const float StandRoll = 12.54f;     // нахил на підніжку після підйому (як на стартовій позиції мопеда)
		private const float RightGain = 7f;         // 1/с: "жорсткість" підйому (більше = різкіше)
		private const float RightMaxAngVel = 3.5f;  // рад/с: обмеження швидкості повороту
		private const float LiftSpeed = 0.9f;       // м/с: початкове підкидання вгору
		private const float RightMaxTime = 2.6f;    // с: максимум на підйом (потім вважаємо завершеним)
		private const float DoneAngle = 10f;        // градуси: підйом завершено, коли ближче до цілі за це
		private const float GraceTime = 2.2f;       // с: утримання стабільності після підйому
		private const float DriveCutTime = 0.6f;    // с: скільки після підйому двигун ще вимкнений
		private const float LaunchTorqueMin = 0.35f;// частка maxTorque, з якої стартує плавне повернення потужності
		private const float GraceAngDamp = 6f;      // 1/с: гасіння кутової швидкості в режимі стабільності
		private const bool Log = true;              // писати в консоль MSCLoader події падіння/підйому

		public bool AutoEnabled = true;             // автопідйом (галочка в налаштуваннях)
		public bool RiderOn;                        // true, коли гравець сидить на цьому мопеді (виставляє Planeta.cs)

		private enum State { Idle, Righting, Grace }
		private State state = State.Idle;

		private Rigidbody rb;
		private Behaviour drive;                    // Drivetrain (через GetComponent("Drivetrain"))
		private FieldInfo fMaxTorque, fThrottle, fClutch;
		private WheelCollider[] wheels;
		private PlayMakerFSM[] fsms;

		private float fallenFor;
		private float lastYaw;
		private bool haveYaw;
		private float stateT;
		private float targetYaw;
		private bool forced;                        // підйом запущено вручну (кнопка)
		private bool driveCut;
		private float torqueBase;                   // maxTorque до зменшення
		private float torqueSet = -1f;              // що ми виставили (щоб не затерти чужу зміну)
		private bool listedFlags;

		private void Awake() { Cache(); }

		private void Cache()
		{
			rb = GetComponent<Rigidbody>();
			drive = GetComponent("Drivetrain") as Behaviour;
			if (drive != null)
			{
				Type t = drive.GetType();
				fMaxTorque = t.GetField("maxTorque");
				fThrottle = t.GetField("throttle");
				fClutch = t.GetField("clutch");
			}
			wheels = GetComponentsInChildren<WheelCollider>(true);
			fsms = GetComponentsInChildren<PlayMakerFSM>(true);
		}

		// Скидання стану (після телепорту / скидання на старт)
		public void Reset()
		{
			if (state != State.Idle) Finish(false);
			fallenFor = 0f;
			forced = false;
		}

		// Кнопка "Stand moped up now": підняти навіть якщо мопед ще не вважається лежачим
		public void StandUpNow()
		{
			if (rb == null || rb.isKinematic) return;
			forced = true;
			Begin();
		}

		public bool IsBusy { get { return state != State.Idle; } }

		private static float TiltOf(Transform t)
		{
			return Vector3.Angle(t.up, Vector3.up);
		}

		private float CurrentYaw()
		{
			Vector3 f = transform.forward;
			f.y = 0f;
			if (f.sqrMagnitude > 0.12f) return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
			return haveYaw ? lastYaw : transform.eulerAngles.y;
		}

		private void FixedUpdate()
		{
			if (rb == null) { Cache(); if (rb == null) return; }
			if (rb.isKinematic) { fallenFor = 0f; return; }   // мопед зараз не симулюється нами (MOP / мережа) - не чіпаємо
			float dt = Time.fixedDeltaTime;
			float tilt = TiltOf(transform);

			if (state == State.Idle)
			{
				if (tilt < StandAngle)
				{
					lastYaw = CurrentYaw();
					haveYaw = true;
				}
				if (!AutoEnabled) { fallenFor = 0f; return; }

				bool slow = rb.velocity.sqrMagnitude < SlowSpeed * SlowSpeed;
				if (tilt > FallAngle)
				{
					if (slow) fallenFor += dt;
				}
				else if (tilt < StandAngle) fallenFor = 0f;

				if (fallenFor >= (RiderOn ? FallHoldRider : FallHold))
				{
					if (Log) ModConsole.Print("[Planeta][Fall] Мопед лежить (нахил " + tilt.ToString("0") + "°) - піднімаю.");
					Begin();
				}
				return;
			}

			stateT += dt;

			if (state == State.Righting)
			{
				CutDrive();
				Quaternion target = Quaternion.Euler(0f, targetYaw, StandRoll);
				Quaternion q = target * Quaternion.Inverse(transform.rotation);
				float ang; Vector3 axis;
				q.ToAngleAxis(out ang, out axis);
				if (ang > 180f) ang -= 360f;
				if (float.IsNaN(axis.x) || float.IsNaN(axis.y) || float.IsNaN(axis.z)) axis = Vector3.up;

				Vector3 w = axis * (ang * Mathf.Deg2Rad * RightGain);
				rb.angularVelocity = Vector3.ClampMagnitude(w, RightMaxAngVel);

				// трохи підкидаємо, поки мопед сильно нахилений, щоб кермо / бік не вгризались у землю
				Vector3 v = rb.velocity;
				v.x *= 0.9f; v.z *= 0.9f;
				if (tilt > 35f) v.y = Mathf.Max(v.y, LiftSpeed * Mathf.Clamp01(tilt / 90f));
				rb.velocity = v;

				if (Mathf.Abs(ang) < DoneAngle || stateT > RightMaxTime) Finish(true);
				return;
			}

			// Grace: мопед стоїть - тримаємо стабільним і плавно повертаємо потужність
			if (state == State.Grace)
			{
				rb.angularVelocity = rb.angularVelocity * Mathf.Clamp01(1f - GraceAngDamp * dt);
				if (stateT < DriveCutTime) CutDrive();
				else
				{
					RestoreDrive();
					RampTorque(Mathf.Clamp01((stateT - DriveCutTime) / Mathf.Max(0.01f, GraceTime - DriveCutTime)));
				}
				// якщо за час grace мопед знову впав - вийти, щоб автопідйом міг спрацювати як завжди
				if (tilt > FallAngle + 10f) { EndGrace(); return; }
				if (stateT >= GraceTime) EndGrace();
			}
		}

		private void Begin()
		{
			if (rb == null || rb.isKinematic) return;
			state = State.Righting;
			stateT = 0f;
			targetYaw = CurrentYaw();
			fallenFor = 0f;
			if (fMaxTorque != null && drive != null && torqueSet < 0f)
			{
				try { torqueBase = Convert.ToSingle(fMaxTorque.GetValue(drive)); }
				catch { torqueBase = 0f; }
			}
			ListFlagsOnce();
			CutDrive();
			rb.WakeUp();
		}

		private void Finish(bool ok)
		{
			state = State.Grace;
			stateT = 0f;
			forced = false;
			if (rb != null) rb.angularVelocity = rb.angularVelocity * 0.2f;
			ResetFallFlags();
			if (Log && ok) ModConsole.Print("[Planeta][Fall] Мопед піднято, плавний старт потужності.");
		}

		private void EndGrace()
		{
			RestoreDrive();
			RestoreTorque();
			state = State.Idle;
			stateT = 0f;
			fallenFor = 0f;
		}

		// ---- Двигун: вимкнути на час підйому ----
		private void CutDrive()
		{
			if (drive != null && drive.enabled) drive.enabled = false;
			driveCut = true;
			if (wheels == null) return;
			for (int i = 0; i < wheels.Length; i++)
			{
				WheelCollider wc = wheels[i];
				if (wc == null) continue;
				wc.motorTorque = 0f;
				wc.brakeTorque = 0f;
			}
			if (fThrottle != null && fThrottle.FieldType == typeof(float)) { try { fThrottle.SetValue(drive, 0f); } catch { } }
			if (fClutch != null && fClutch.FieldType == typeof(float)) { try { fClutch.SetValue(drive, 0f); } catch { } }
		}

		private void RestoreDrive()
		{
			if (!driveCut) return;
			driveCut = false;
			if (drive != null) drive.enabled = true;
		}

		// м'який старт: maxTorque від LaunchTorqueMin до 100% за час grace (1-ша передача не перекидає мопед)
		private void RampTorque(float k)
		{
			if (fMaxTorque == null || drive == null || torqueBase <= 0f) return;
			try
			{
				float cur = Convert.ToSingle(fMaxTorque.GetValue(drive));
				// якщо хтось інший (синхронізація КПП) змінив значення - не затираємо його
				if (torqueSet >= 0f && Mathf.Abs(cur - torqueSet) > 0.001f && Mathf.Abs(cur - torqueBase) > 0.001f) { torqueBase = cur; }
				float v = torqueBase * Mathf.Lerp(LaunchTorqueMin, 1f, k);
				fMaxTorque.SetValue(drive, v);
				torqueSet = v;
			}
			catch { }
		}

		private void RestoreTorque()
		{
			if (fMaxTorque == null || drive == null || torqueSet < 0f) { torqueSet = -1f; return; }
			try
			{
				float cur = Convert.ToSingle(fMaxTorque.GetValue(drive));
				if (Mathf.Abs(cur - torqueSet) < 0.001f) fMaxTorque.SetValue(drive, torqueBase);
			}
			catch { }
			torqueSet = -1f;
		}

		// ---- FSM-прапорці "fall..." (якщо гра ставить їх при падінні) ----
		private void ListFlagsOnce()
		{
			if (listedFlags) return;
			listedFlags = true;
			try
			{
				string names = "";
				if (fsms == null) fsms = GetComponentsInChildren<PlayMakerFSM>(true);
				for (int i = 0; i < fsms.Length; i++)
				{
					if (fsms[i] == null) continue;
					foreach (FsmBool b in fsms[i].FsmVariables.BoolVariables)
						if (b.Name != null && b.Name.ToLower().Contains("fall")) names += fsms[i].FsmName + "." + b.Name + "=" + b.Value + " ";
				}
				if (Log) ModConsole.Print("[Planeta][Fall] FSM-прапорці падіння: " + (names.Length > 0 ? names : "нема"));
			}
			catch (Exception e) { ModConsole.Print("[Planeta][Fall] ListFlags: " + e.Message); }
		}

		private void ResetFallFlags()
		{
			try
			{
				if (fsms == null) return;
				for (int i = 0; i < fsms.Length; i++)
				{
					if (fsms[i] == null) continue;
					foreach (FsmBool b in fsms[i].FsmVariables.BoolVariables)
						if (b.Name != null && b.Name.ToLower().Contains("fall") && b.Value) b.Value = false;
				}
			}
			catch (Exception e) { ModConsole.Print("[Planeta][Fall] ResetFlags: " + e.Message); }
		}

		private void OnDisable()
		{
			// об'єкт вимкнули (MOP / зміна сцени) посеред підйому: повернути двигун і момент
			if (state != State.Idle) EndGrace();
			else RestoreDrive();
		}
	}
}
