using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SimHub.Plugins;
using SimHub.Plugins.ProfilesCommon;
using WoteverLocalization;

namespace User.BDHEnhancedControls
{
    public sealed class BdhNativeProfile : ProfileBase<BdhNativeProfile, BdhNativeProfileSettings>, IProfile
    {
        private JObject _values;

        public JObject Values
        {
            get => _values;
            set
            {
                _values = (JObject)value?.DeepClone();
                if (_values != null)
                {
                    RemoveInterfaceState(_values);
                }
            }
        }

        private static void RemoveInterfaceState(JToken token)
        {
            if (token is JObject obj)
            {
                obj.Remove("IsExpanded");
                obj.Remove("BlockOrder");
                foreach (JProperty property in obj.Properties().ToList())
                {
                    RemoveInterfaceState(property.Value);
                }
            }
            else if (token is JArray array)
            {
                foreach (JToken item in array)
                {
                    RemoveInterfaceState(item);
                }
            }
        }

        public bool MigrationNeedsReview { get; set; }

        [JsonIgnore]
        public override Control ProfileContentControl => null;

        public override void CopyProfilePropertiesFrom(BdhNativeProfile source)
        {
            Name = source.Name;
            Description = source.Description;
            Author = source.Author;
            GameCode = source.GameCode;
            TargetGameFamily = source.TargetGameFamily;
            MigrationNeedsReview = false;
            CarChoices.Clear();
            foreach (CarChoice car in source.CarChoices)
            {
                CarChoices.Add(new CarChoice
                {
                    GameCode = car.GameCode,
                    CarId = car.CarId,
                    CarModel = car.CarModel
                });
            }
        }

        public static BdhNativeProfile FromLegacy(string name, ParameterProfile legacy)
        {
            if (legacy?.Values == null)
            {
                throw new InvalidOperationException("The legacy profile does not contain any parameters.");
            }

            var profile = new BdhNativeProfile
            {
                Name = name,
                GameCode = legacy.Game,
                MigrationNeedsReview = true,
                Description = SLoc.GetValue("BDHEnhancedControls_ProfileMigrationDescription",
                    "Imported profile: review its game, cars and automatic selection."),
                Values = JObject.FromObject(legacy.Values)
            };
            if (!string.IsNullOrWhiteSpace(legacy.Car))
            {
                profile.CarChoices.Add(new CarChoice
                {
                    GameCode = legacy.Game,
                    CarId = legacy.Car,
                    CarModel = legacy.Car
                });
            }
            return profile;
        }

        public ParameterProfile ToParameterProfile()
        {
            if (Values == null)
            {
                throw new InvalidOperationException("The profile does not contain any parameters.");
            }

            Dictionary<string, ConditionalValue> values = Values.ToObject<Dictionary<string, ConditionalValue>>();
            if (values == null || !values.Values.Any(value => value != null))
            {
                throw new InvalidOperationException("The profile does not contain any parameters.");
            }
            return new ParameterProfile { Values = values };
        }
    }

    public sealed class BdhNativeProfileSettings : ProfileSettingsBase<BdhNativeProfile, BdhNativeProfileSettings>
    {
        public bool LegacyMigrationComplete { get; set; }
        public bool LegacyRenameMigrationComplete { get; set; }

        public bool AutoSelectProfiles
        {
            get => EnablePerGameProfile;
            set => EnablePerGameProfile = value;
        }

        [JsonIgnore]
        public Func<JObject> CaptureValues { get; set; }

        public override string FileFilter => "BDH Active Shifter – Enhanced Controls profile (*.json)|*.json";
        public override string FileExtension => ".json";

        public override void InitProfile(BdhNativeProfile profile)
        {
            profile.Settings = this;
        }

        public override void SetProfileDefaults(BdhNativeProfile profile)
        {
            profile.Values = CaptureValues();
        }
    }
}
