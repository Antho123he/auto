using System.Collections.Generic;
using UnityEngine;

namespace StupidTemplate.Patches
{
	/// <summary>
	/// Movement policy: real contacts only, with the user's explicit branch-assist
	/// exception. Ground/wall strokes and legacy artificial forces stay unassisted.
	/// Branch assist is one capped gaze launch from current native wood hand contact;
	/// no proximity launch, repeated airborne steering or disabled world colliders.
	/// check_natural_motion.ps1 permits only the audited contact-gated writer.
	/// Historical rationale for the refused legacy sites:
	/// Existing wall stabilizers, jukes, tag lunges and fabricated platforms stay
	/// refused; enabling branch assistance must not enable those legacy behaviors.
	///
	/// The only authorized body write is TryApplyBranchContactAssist; all legacy
	/// RefuseBodyForce sites remain refusals. The guard rejects other body writers.
	/// </summary>
	public static class NaturalMotion
	{
		/// <summary>All assisted launches still require a real native hand contact.</summary>
		public static bool HandContactOnly = true;

		public static int BranchAssists { get; private set; }
		public static float LastBranchAssistSpeed { get; private set; }
		public static void RecordBranchAssist(Vector3 velocity)
		{
			BranchAssists++;
			LastBranchAssistSpeed = velocity.magnitude;
		}

		/// <summary>How many artificial body forces have been declined this session.</summary>
		public static int RefusedBodyForces { get; private set; }

		/// <summary>Which site last tried to move the player without contact.</summary>
		public static string LastRefusedSite { get; private set; } = "";

		/// <summary>How hard the last declined push would have been, in m/s.</summary>
		public static float LastRefusedMagnitude { get; private set; }

		/// <summary>Time.time of the most recent refusal, so the panel can show staleness.</summary>
		public static float LastRefusedTime { get; private set; }

		/// <summary>Per-site tally, so the panel can name the mechanics that keep trying.</summary>
		private static readonly Dictionary<string, int> RefusalsBySite = new Dictionary<string, int>();

		/// <summary>Seconds since the last refusal, or -1 when nothing has been refused yet.</summary>
		public static float SecondsSinceLastRefusal => RefusedBodyForces == 0 ? -1f : Mathf.Max(0f, Time.time - LastRefusedTime);

		/// <summary>Per-site breakdown, busiest first. Allocates a copy, so call this for
		/// on-screen display only - never from a per-step physics path.</summary>
		public static List<KeyValuePair<string, int>> RefusalBreakdown()
		{
			List<KeyValuePair<string, int>> list = new List<KeyValuePair<string, int>>(RefusalsBySite);
			list.Sort((KeyValuePair<string, int> a, KeyValuePair<string, int> b) => b.Value.CompareTo(a.Value));
			return list;
		}

		/// <summary>Clears the counters so you can watch a fresh climb from zero.</summary>
		public static void ResetCounters()
		{
			BranchAssists = 0;
			LastBranchAssistSpeed = 0f;
			RefusedBodyForces = 0;
			LastRefusedSite = "";
			LastRefusedMagnitude = 0f;
			LastRefusedTime = 0f;
			RefusalsBySite.Clear();
		}

		/// <summary>
		/// Called wherever this mod used to write the player's rigidbody velocity.
		/// The intended force is recorded for diagnostics and then dropped on the
		/// floor. Only the separate audited branch-contact assist may write velocity.
		/// </summary>
		public static void RefuseBodyForce(string site, Vector3 intended = default)
		{
			RefusedBodyForces++;
			LastRefusedSite = site;
			LastRefusedMagnitude = intended.magnitude;
			LastRefusedTime = Time.time;
			RefusalsBySite.TryGetValue(site, out int seen);
			RefusalsBySite[site] = seen + 1;
		}
	}
}
