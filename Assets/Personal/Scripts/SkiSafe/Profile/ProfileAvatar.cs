using System;

namespace SkiSafe
{
    /// <summary>
    /// How a kid profile is identified: an animal icon plus a colour (no typed names, so no unknown
    /// characters ever reach the CJK font subset). Two profiles on one device can't share an avatar.
    /// </summary>
    [Serializable]
    public struct ProfileAvatar : IEquatable<ProfileAvatar>
    {
        public AvatarAnimal animal;
        public int color;

        public ProfileAvatar(AvatarAnimal animal, int color)
        {
            this.animal = animal;
            this.color = color;
        }

        public bool IsValid => Enum.IsDefined(typeof(AvatarAnimal), animal) && color >= 0 && color < AvatarPalette.Count;

        public bool Equals(ProfileAvatar o) => animal == o.animal && color == o.color;
        public override bool Equals(object obj) => obj is ProfileAvatar o && Equals(o);
        public override int GetHashCode() => ((int)animal * 397) ^ color;
        public override string ToString() => animal + "/" + color;
    }
}
