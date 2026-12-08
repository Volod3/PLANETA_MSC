using System;
using System.Collections.Generic;
using MSCLoader;
using UnityEngine;

namespace Planeta
{
	// Підйом мопеда після падіння.
	// Принципи (щоб не було крашів і повторних падінь):
	//  - ніяких телепортів, обнулення стану Rigidbody через kinematic або запису transform напряму:
	//    мопед ПЛАВНО розвертається в вертикаль через Rigidbody.MoveRotation і трохи піднімається;
	//  - після підйому потужність двигуна наростає поступово (RampTime), тому на 1-й передачі
	//    мопед не вистрибує з-під себе й не падає знову;
	//  - поки мопед піднімається й розганяється, штатні циклічні звуки (вітер/гравій/занос) глушаться:
	//    на боці колеса прокручуються й дають "кашу" з звуків трави/асфальту;
	//  - усі значення перевіряються на NaN/Infinity.
	public class PlanetaFall : MonoBehaviour
	{
		public static bool Busy;                 // true, поки йде підйом/розгін (інші кроки мода не чіпають двигун)

		private const float LyingAngle = 55f;    // нахил (°), після якого мопед вважається лежачим
		private const float LyingTime = 1.2f;    // с: скільки він має пролежати
		private const float MaxSpeed = 1.5f;     // м/с: швидше - ще їде/ковзає, не чіпаємо
		private const float RightSpeed = 140f;   // °/с: швидкість розвороту в вертикаль
		private const float LiftTotal = 0.30f;   // м: наскільки трохи підняти над землею під час підйому
		private const float RightMax = 2.5f;     // с: ліміт підйому
		private const float RampTime = 3.0f;     // с: розгін потужності після підйому
		private const float RampStart = 0.2f;    // частка потужності на початку розгону
		private const float Cooldown = 4f;       // с: пауза перед наступною перевіркою

		private enum St { Idle, Righting, Ramp }
		private St st = St.Idle;
		private Rigidbody rb;
		private Drivetrain drive;
		private float lyingSince = -1f;
		private float nextCheck;
		private float stT;
		private float coolUntil;
		private float basePower;
		private float liftDone;
		private Quaternion target;
		private readonly List<AudioSource> muted = new List<AudioSource>();

		private void Awake()
		{
			rb = GetComponent<Rigidbody>();
			drive = GetComponent<Drivetrain>();
		}

		private static bool Bad(Vector3 v)
		{
			return float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z)
				|| float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z);
		}

		private void Update()
		{
			if (st != St.Idle || rb == null) return;
			if (Time.time < nextCheck) return;
			nextCheck = Time.time + 0.2f;
			if (rb.isKinematic || Time.time < coolUntil || Bad(transform.position)) { lyingSince = -1f; return; }

			float tilt = Vector3.Angle(transform.up, Vector3.up);
			if (tilt > LyingAngle && rb.velocity.magnitude < MaxSpeed)
			{
				if (lyingSince < 0f) lyingSince = Time.time;
				else if (Time.time - lyingSince >= LyingTime) Begin(tilt);
			}
			else lyingSince = -1f;
		}

		private void Begin(float tilt)
		{
			lyingSince = -1f;
			Vector3 f = transform.forward;
			f.y = 0f;
			float yaw = f.sqrMagnitude > 0.01f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : transform.eulerAngles.y;
			target = Quaternion.Euler(0f, yaw, 0f);
			basePower = drive != null ? drive.powerMultiplier : 0f;
			liftDone = 0f;
			stT = 0f;
			st = St.Righting;
			Busy = true;
			MuteSurface(true);
			ModConsole.Print("[Planeta][Fall] Мопед лежить (нахил " + tilt.ToString("0") + "°) - плавно піднімаю.");
		}

		private void FixedUpdate()
		{
			if (st == St.Idle || rb == null) return;
			if (rb.isKinematic || Bad(rb.position)) { Finish(); return; }
			float dt = Time.fixedDeltaTime;
			stT += dt;

			if (st == St.Righting)
			{
				rb.velocity = Vector3.zero;
				rb.angularVelocity = Vector3.zero;
				Quaternion next = Quaternion.RotateTowards(rb.rotation, target, RightSpeed * dt);
				rb.MoveRotation(next);
				if (liftDone < LiftTotal)
				{
					float step = Mathf.Min(LiftTotal - liftDone, LiftTotal * dt * 2f);
					liftDone += step;
					rb.MovePosition(rb.position + Vector3.up * step);
				}
				if (Quaternion.Angle(rb.rotation, target) < 4f || stT > RightMax)
				{
					st = St.Ramp;
					stT = 0f;
					ModConsole.Print("[Planeta][Fall] Мопед піднято, потужність наростає поступово.");
				}
				return;
			}

			// Ramp: потужність 20% -> 100% (smoothstep)
			float k = Mathf.Clamp01(stT / RampTime);
			float s = k * k * (3f - 2f * k);
			if (drive != null) drive.powerMultiplier = basePower * Mathf.Lerp(RampStart, 1f, s);
			if (k >= 1f) Finish();
		}

		private void Finish()
		{
			if (drive != null && basePower > 0f) drive.powerMultiplier = basePower;
			MuteSurface(false);
			st = St.Idle;
			Busy = false;
			lyingSince = -1f;
			coolUntil = Time.time + Cooldown;
		}

		private void MuteSurface(bool on)
		{
			try
			{
				if (on)
				{
					muted.Clear();
					foreach (AudioSource a in GetComponentsInChildren<AudioSource>(true))
					{
						if (a == null || !a.loop || a.mute) continue;
						if (a.name.StartsWith("Planeta")) continue;   // власні голоси двигуна
						a.mute = true;
						muted.Add(a);
					}
				}
				else
				{
					foreach (AudioSource a in muted) if (a != null) a.mute = false;
					muted.Clear();
				}
			}
			catch (Exception e) { ModConsole.Print("[Planeta][Fall] MuteSurface: " + e.Message); }
		}

		private void OnDisable() { if (st != St.Idle) Finish(); }
		private void OnDestroy() { Busy = false; }
	}
}
