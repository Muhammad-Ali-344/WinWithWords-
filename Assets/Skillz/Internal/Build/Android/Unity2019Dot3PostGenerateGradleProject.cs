#if UNITY_EDITOR && UNITY_ANDROID && UNITY_2019_3_OR_NEWER
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEngine;
using SkillzSDK.Settings;

namespace SkillzSDK.Internal.Build.Android
{
	/// <summary>
	/// For Unity 2019.3 and later. Receives a callback after a Gradle based,
	/// Android Studio project has been exported, but before it is compiled.
	/// This class will make necessary modifications to the project that Skillz
	/// requires for a successful integration.
	/// </summary>
	internal sealed class Unity2019Dot3PostGenerateGradleProject : PostGenerateGradleAndroidProject, IPostGenerateGradleAndroidProject
	{
		private const string Src = "src";
		private const string Main = "main";
		private const string Launcher = "launcher";
		private const string UnityLibrary = "unityLibrary";

		protected override string SourceResourcesFolder
		{
			get
			{
				return Path.Combine(Application.dataPath, "Skillz", "Resources", "2019.3");
			}
		}

		public void OnPostGenerateGradleAndroidProject(string basePath)
		{
			var path = CoerceBasePath(basePath);
			ModifyGradleProject(path);
			AddAppLovinAdReviewToRootGradle(path);
			AddAppLovinAdReviewToLauncherGradle(path);
			ForceMetricsPerformanceVersion(path);
		}

		private void ForceMetricsPerformanceVersion(string basePath)
		{
			var launcherGradlePath = Path.Combine(basePath, Launcher, BuildDotGradle);
			if (!File.Exists(launcherGradlePath))
			{
				return;
			}

			const string forceDirective = "resolutionStrategy.force 'androidx.metrics:metrics-performance:1.0.0-beta01'";
			var content = File.ReadAllText(launcherGradlePath);
			if (content.Contains(forceDirective))
			{
				Debug.Log(string.Format(Constants.LogFormat, "Launcher build.gradle already forces metrics-performance:1.0.0-beta01; skipping."));
				return;
			}

			var allLines = File.ReadAllLines(launcherGradlePath).ToList();

			var configsAllIndex = allLines.FindIndex(line => line.TrimStart().StartsWith("configurations.all"));
			if (configsAllIndex != -1)
			{
				var configLine = allLines[configsAllIndex];
				var baseIndent = new string(configLine.TakeWhile(char.IsWhiteSpace).ToArray());
				var innerIndent = baseIndent + "\t";

				if (configLine.TrimEnd().EndsWith("}"))
				{
					// Single-line block, e.g. "configurations.all { resolutionStrategy.force '...' }"
					// Expand to multi-line and append the new directive
					var openBraceIdx = configLine.IndexOf('{');
					var closeBraceIdx = configLine.LastIndexOf('}');
					var existingContent = configLine.Substring(openBraceIdx + 1, closeBraceIdx - openBraceIdx - 1).Trim();

					allLines[configsAllIndex] = $"{baseIndent}configurations.all {{";
					var insertIdx = configsAllIndex + 1;
					if (!string.IsNullOrEmpty(existingContent))
					{
						allLines.Insert(insertIdx, $"{innerIndent}{existingContent}");
						insertIdx++;
					}
					allLines.Insert(insertIdx, $"{innerIndent}{forceDirective}");
					allLines.Insert(insertIdx + 1, $"{baseIndent}}}");
				}
				else
				{
					// Multi-line block, insert right after the opening line
					allLines.Insert(configsAllIndex + 1, $"{innerIndent}{forceDirective}");
				}
			}
			else
			{
				var androidBlockIndex = allLines.FindIndex(line => line.TrimStart().StartsWith("android {"));
				if (androidBlockIndex != -1)
				{
					// Insert inside android { } to match the template structure
					var androidIndent = new string(allLines[androidBlockIndex].TakeWhile(char.IsWhiteSpace).ToArray());
					var blockIndent = androidIndent + "\t";
					var innerIndent = blockIndent + "\t";
					allLines.Insert(androidBlockIndex + 1, $"{blockIndent}configurations.all {{");
					allLines.Insert(androidBlockIndex + 2, $"{innerIndent}{forceDirective}");
					allLines.Insert(androidBlockIndex + 3, $"{blockIndent}}}");
					allLines.Insert(androidBlockIndex + 4, "");
				}
				else
				{
					Debug.LogWarning(string.Format(Constants.LogFormat, "Could not find a suitable location in launcher build.gradle to force metrics-performance version."));
					return;
				}
			}

			File.WriteAllText(launcherGradlePath, string.Join("\n", allLines));
			Debug.Log(string.Format(Constants.LogFormat, $"Forced androidx.metrics:metrics-performance:1.0.0-beta01 in '{launcherGradlePath}'"));
		}

		protected override void ModifyAndroidManifests(string basePath)
		{
			ModifyLauncherManifest(Path.Combine(basePath, Launcher, Src, Main, AndroidManifestDotXml));
			ModifyUnityLibraryManifest(Path.Combine(basePath, UnityLibrary, Src, Main, AndroidManifestDotXml));
		}

		protected override string GetProguardRulesProPath(string basePath)
		{
			return Path.Combine(basePath, Launcher, "proguard-rules.pro");
		}

		protected override string GetMultidexKeepPath(string basePath)
		{
			return Path.Combine(basePath, Launcher, "multidex-keep.txt");
		}

		protected override void PerformMiscWork(string basePath)
		{
			FileUtil.ReplaceFile(Path.Combine(PluginsFolder, "consumer-rules.pro"), Path.Combine(basePath, UnityLibrary, "consumer-rules.pro"));
		}

		/// <summary>
		/// Inserts the AppLovin Quality Service (Ad Review) maven repo and classpath inside the existing
		/// allprojects { buildscript { ... } } block so they are in the same buildscript as the rest.
		/// Uses brace-matching to find the closing brace of repositories and dependencies; no reliance on **BUILD_SCRIPT_DEPS** etc.
		/// Same logic as the reference: find "repositories {" / "dependencies {", track depth to closing "}", insert line before that with indent + tab.
		/// </summary>
		private void AddAppLovinAdReviewToRootGradle(string basePath)
		{
			var rootGradlePath = Path.Combine(basePath, BuildDotGradle);
			if (!File.Exists(rootGradlePath))
			{
				return;
			}

			const string marker = "AppLovinQualityServiceGradlePlugin";
			var content = File.ReadAllText(rootGradlePath);
			if (content.Contains(marker))
			{
				Debug.Log(string.Format(Constants.LogFormat, "Root build.gradle already contains MAX Ad Review plugin; skipping."));
				return;
			}

			Debug.Log(string.Format(Constants.LogFormat, $"Adding MAX Ad Review (AppLovin Quality Service) to '{rootGradlePath}'"));

			const string AppLovinMavenRepo = "maven { url 'https://artifacts.applovin.com/android' }";
			const string AppLovinQualityServiceClasspath = "classpath \"com.applovin.quality:AppLovinQualityServiceGradlePlugin:5.11.2\"";

			var allLines = File.ReadAllLines(rootGradlePath);
			var lineList = new List<string>(allLines);

			// Insert maven repo in buildscript.repositories (just before the block's closing brace)
			var reposStartIndex = lineList.FindIndex(line => line.TrimStart().StartsWith("repositories {"));
			if (reposStartIndex != -1)
			{
				var depth = lineList[reposStartIndex].Count(c => c == '{') - lineList[reposStartIndex].Count(c => c == '}');
				var closingBraceIndex = -1;
				for (var i = reposStartIndex + 1; i < lineList.Count; i++)
				{
					depth += lineList[i].Count(c => c == '{') - lineList[i].Count(c => c == '}');
					if (depth == 0) { closingBraceIndex = i; break; }
				}
				if (closingBraceIndex != -1)
				{
					var closingIndent = new string(lineList[closingBraceIndex].TakeWhile(char.IsWhiteSpace).ToArray());
					var lineIndent = closingIndent + "\t";
					lineList.Insert(closingBraceIndex, $"{lineIndent}{AppLovinMavenRepo}");
				}
				else
				{
					Debug.LogWarning(string.Format(Constants.LogFormat, $"Could not find end of repositories block in '{rootGradlePath}' to add AppLovin maven repo"));
				}
			}
			else
			{
				Debug.LogWarning(string.Format(Constants.LogFormat, $"Could not find repositories block in '{rootGradlePath}' to add AppLovin maven repo"));
			}

			// Insert classpath in buildscript.dependencies (just before the block's closing brace)
			var depsStartIndex = lineList.FindIndex(line => line.TrimStart().StartsWith("dependencies {"));
			if (depsStartIndex != -1)
			{
				var depth = lineList[depsStartIndex].Count(c => c == '{') - lineList[depsStartIndex].Count(c => c == '}');
				var closingBraceIndex = -1;
				for (var i = depsStartIndex + 1; i < lineList.Count; i++)
				{
					depth += lineList[i].Count(c => c == '{') - lineList[i].Count(c => c == '}');
					if (depth == 0) { closingBraceIndex = i; break; }
				}
				if (closingBraceIndex != -1)
				{
					var closingIndent = new string(lineList[closingBraceIndex].TakeWhile(char.IsWhiteSpace).ToArray());
					var lineIndent = closingIndent + "\t";
					lineList.Insert(closingBraceIndex, $"{lineIndent}{AppLovinQualityServiceClasspath}");
				}
				else
				{
					Debug.LogWarning(string.Format(Constants.LogFormat, $"Could not find end of dependencies block in '{rootGradlePath}' to add AppLovin classpath"));
				}
			}
			else
			{
				Debug.LogWarning(string.Format(Constants.LogFormat, $"Could not find dependencies block in '{rootGradlePath}' to add AppLovin classpath"));
			}

			File.WriteAllText(rootGradlePath, string.Join("\n", lineList));
		}

		private void AddAppLovinAdReviewToLauncherGradle(string basePath)
		{
			var launcherGradlePath = Path.Combine(basePath, Launcher, BuildDotGradle);
			if (!File.Exists(launcherGradlePath))
			{
				return;
			}

			const string marker = "applovin-quality-service";
			var content = File.ReadAllText(launcherGradlePath);
			if (content.Contains(marker))
			{
				Debug.Log(string.Format(Constants.LogFormat, "Launcher build.gradle already contains MAX Ad Review plugin; skipping."));
				return;
			}

			Debug.Log(string.Format(Constants.LogFormat, $"Adding MAX Ad Review (applovin-quality-service) to '{launcherGradlePath}'"));

			// Insert apply plugin and applovin block right after com.android.application
			const string androidApplicationPlugin = "apply plugin: 'com.android.application'";
			const string appBlock = "apply plugin: 'applovin-quality-service'\napplovin {\n\tapiKey \"5b41fe93fd170dec2235e39cd961f4ff08e8def7c1a3509f0dbde8110029f8b695e0a59dff94785e6c3d8d\"\n}\n";
			if (content.Contains(androidApplicationPlugin))
			{
				content = content.Replace(androidApplicationPlugin, androidApplicationPlugin + "\n" + appBlock);
			}
			else
			{
				// Fallback: append at end if pattern not found
				content = content.TrimEnd() + "\n\n" + appBlock + "\n";
			}

			File.WriteAllText(launcherGradlePath, content);
		}

		private void ModifyLauncherManifest(string manifestPath)
		{
			Debug.Log(string.Format(Constants.LogFormat, $"Writing Skillz specific data to '{manifestPath}'"));

			var manifest = new AndroidManifest(manifestPath);

			manifest.SetSupportsScreens(small: true, normal: true, large: true, xLarge: true, anyDensity: true);
			manifest.SetApplicationTheme("@android:style/Theme.NoTitleBar.Fullscreen");

			// See: https://developer.android.com/about/versions/pie/android-9.0-changes-28#apache-p
			manifest.AddUsesLibrary("org.apache.http.legacy", false);

			manifest.Save();
		}

		private void ModifyUnityLibraryManifest(string manifestPath)
		{
			Debug.Log(string.Format(Constants.LogFormat, $"Writing Skillz specific data to '{manifestPath}'"));

			const string skillzActivityName = "com.skillz.activity.UnityGameActivity";

			var manifest = new AndroidManifest(manifestPath);

			manifest.SetStartingActivityName(skillzActivityName);
			manifest.SetLaunchMode("singleTop");
			manifest.SetClearTaskOnLaunch("false");
			manifest.SetAlwaysRetainTaskState("true");
			manifest.SetExported("true");

			manifest.AddMetadataElement("skillz_allow_exit", SkillzSettings.Instance.AllowSkillzExit.ToString().ToLowerInvariant());
			manifest.AddMetadataElement("skillz_game_has_sync_bot", SkillzSettings.Instance.HasSyncBot.ToString().ToLowerInvariant());
			manifest.AddMetadataElement("skillz_game_id", SkillzSettings.Instance.GameID.ToString());
			manifest.AddMetadataElement("skillz_production", (SkillzSettings.Instance.Environment == Environment.Production).ToString().ToLowerInvariant());
			manifest.AddMetadataElement("skillz_game_activity", skillzActivityName);
			manifest.AddMetadataElement("skillz_orientation", SkillzSettings.Instance.Orientation.ToString().ToLowerInvariant());
			manifest.AddMetadataElement("skillz_is_unity", "true");

			manifest.AddUsesFeature("glEsVersion", "0x00020000");

			manifest.Save();
		}

		protected override string GetGradlePath(string basePath)
		{
			return Path.Combine(basePath, UnityLibrary, BuildDotGradle);
		}

		protected override string GetFirebaseManifestPath(string basePath)
		{
			return Path.Combine(basePath, UnityLibrary, Firebase, AndroidManifestDotXml);
		}

		protected override string GetFirebaseGradlePath(string basePath)
		{
			return Path.Combine(basePath, UnityLibrary, Firebase, BuildDotGradle);
		}

		private static string CoerceBasePath(string basePath)
		{
			var pathComponents = basePath.Split(Path.DirectorySeparatorChar);
			if (string.CompareOrdinal(pathComponents[pathComponents.Length - 1], UnityLibrary) != 0)
			{
				Debug.Log(string.Format(Constants.LogFormat, $"No need to coerce base path '{basePath}'"));
				return basePath;
			}

			pathComponents =  pathComponents.Take(pathComponents.Length - 1).ToArray();
			var coercedPath = string.Join(new string(Path.DirectorySeparatorChar, 1), pathComponents);
			Debug.Log(string.Format(Constants.LogFormat, $"Coerced base path to '{coercedPath}'"));

			return coercedPath;
		}
	}
}
#endif // UNITY_EDITOR && UNITY_ANDROID && UNITY_2019_3_OR_NEWER