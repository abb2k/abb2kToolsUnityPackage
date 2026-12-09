#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace Abb2kTools
{
    internal readonly struct UnityObjectIdentity : IEquatable<UnityObjectIdentity>
    {
        private readonly int _instanceId;
#if UNITY_6000_3_OR_NEWER
        private readonly EntityId _entityId;

        private UnityObjectIdentity(EntityId entityId)
        {
            _instanceId = default;
            _entityId = entityId;
        }
#else
        private UnityObjectIdentity(int instanceId)
        {
            _instanceId = instanceId;
        }
#endif

        internal static UnityObjectIdentity GetKey(UnityEngine.Object target)
        {
#if UNITY_6000_3_OR_NEWER
            return new UnityObjectIdentity(target.GetEntityId());
#else
            return new UnityObjectIdentity(target.GetInstanceID());
#endif
        }

        internal static bool IsAssetPreviewLoading(UnityEngine.Object target)
        {
#if UNITY_6000_3_OR_NEWER
            return AssetPreview.IsLoadingAssetPreview(target.GetEntityId());
#else
            return AssetPreview.IsLoadingAssetPreview(target.GetInstanceID());
#endif
        }

        public bool Equals(UnityObjectIdentity other)
        {
#if UNITY_6000_3_OR_NEWER
            return _entityId.Equals(other._entityId);
#else
            return _instanceId == other._instanceId;
#endif
        }

        public override bool Equals(object obj)
        {
            return obj is UnityObjectIdentity other && Equals(other);
        }

        public override int GetHashCode()
        {
#if UNITY_6000_3_OR_NEWER
            return _entityId.GetHashCode();
#else
            return _instanceId;
#endif
        }

    }

    public readonly struct UnityObjectKey : IEquatable<UnityObjectKey>
    {
        private readonly UnityObjectIdentity _target;
        private readonly UnityObjectIdentity _related;
        private readonly string _path;
        private readonly string _qualifier;

        internal UnityObjectKey(
            UnityObjectIdentity target,
            string path,
            string qualifier = null)
        {
            _target = target;
            _related = default;
            _path = path ?? string.Empty;
            _qualifier = qualifier ?? string.Empty;
        }

        internal UnityObjectKey(
            UnityObjectIdentity target,
            string path,
            UnityObjectIdentity related)
        {
            _target = target;
            _related = related;
            _path = path ?? string.Empty;
            _qualifier = string.Empty;
        }

        public bool Equals(UnityObjectKey other)
        {
            return _target.Equals(other._target) &&
                   _related.Equals(other._related) &&
                   string.Equals(_path ?? string.Empty, other._path ?? string.Empty, StringComparison.Ordinal) &&
                   string.Equals(_qualifier ?? string.Empty, other._qualifier ?? string.Empty, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is UnityObjectKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = _target.GetHashCode();
                hash = (hash * 397) ^ _related.GetHashCode();
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_path ?? string.Empty);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_qualifier ?? string.Empty);
                return hash;
            }
        }
    }
}
#endif
