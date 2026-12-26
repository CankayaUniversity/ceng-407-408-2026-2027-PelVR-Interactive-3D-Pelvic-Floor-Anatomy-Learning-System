using System;
using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using PelVR.Anatomy.Modular;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>Who may move, select and restyle the anatomy model right now. Append new users at the end.</summary>
    public enum AnatomyModelOwner { Classroom, Atlas, AssemblyStation }

    /// <summary>
    /// A system that uses the shared anatomy model. It touches the model's transform, renderers, colliders, highlights and
    /// parts only between <see cref="OnModelGranted"/> and <see cref="OnModelRevoked"/>, and leaves nothing behind.
    /// </summary>
    public interface IAnatomyModelClient
    {
        AnatomyModelOwner Role { get; }
        void OnModelGranted(SharedAnatomyModel model);
        void OnModelRevoked(SharedAnatomyModel model);
    }

    /// <summary>
    /// The room has one anatomy model. This component on its root hands it from one system to another, so two systems never
    /// control the same transform, material, visibility or selection. The classroom owns it unless someone asked for it.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-120)] // clients register in OnEnable, before the model's own scripts run
    public class SharedAnatomyModel : MonoBehaviour
    {
        public const AnatomyModelOwner DefaultOwner = AnatomyModelOwner.Classroom;

        readonly Dictionary<AnatomyModelOwner, IAnatomyModelClient> clients = new Dictionary<AnatomyModelOwner, IAnatomyModelClient>();
        AnatomySelectionService selection;
        ModularAnatomyController parts;

        public AnatomyModelOwner Owner { get; private set; } = DefaultOwner;
        public event Action<AnatomyModelOwner> OwnerChanged;

        /// <summary>The loaded model (rooms swap it at start, so it is looked up when first needed).</summary>
        public AnatomySelectionService Selection
        {
            get
            {
                if (selection == null) selection = GetComponentInChildren<AnatomySelectionService>();
                return selection;
            }
        }

        public ModularAnatomyController Parts
        {
            get
            {
                if (parts == null) parts = GetComponentInChildren<ModularAnatomyController>();
                return parts;
            }
        }

        /// <summary>Life-size anatomical reference space (metres): measurements and part positions are defined here.</summary>
        public Transform ReferenceSpace
        {
            get
            {
                var marked = GetComponentInChildren<AnatomyReferenceSpace>();
                return marked != null ? marked.transform : Selection != null ? Selection.transform : transform;
            }
        }

        public void Register(IAnatomyModelClient client)
        {
            if (clients.TryGetValue(client.Role, out var other) && other != client)
            {
                Debug.LogError($"SharedAnatomyModel: {client.Role} is already registered.", this);
                return;
            }
            clients[client.Role] = client;
        }

        public void Unregister(IAnatomyModelClient client)
        {
            if (!clients.TryGetValue(client.Role, out var known) || known != client) return;
            if (Owner == client.Role && Owner != DefaultOwner) Release(client.Role);
            clients.Remove(client.Role);
        }

        /// <summary>Takes the model over from the classroom. Refused while another system is using it.</summary>
        public bool Request(AnatomyModelOwner owner)
        {
            if (Owner == owner) return true;
            if (Owner != DefaultOwner || !clients.ContainsKey(owner)) return false;
            HandOver(owner);
            return true;
        }

        /// <summary>Gives the model back to the classroom.</summary>
        public void Release(AnatomyModelOwner owner)
        {
            if (Owner == owner && owner != DefaultOwner) HandOver(DefaultOwner);
        }

        void HandOver(AnatomyModelOwner next)
        {
            if (clients.TryGetValue(Owner, out var before)) before.OnModelRevoked(this);
            Owner = next;
            if (clients.TryGetValue(next, out var after)) after.OnModelGranted(this);
            OwnerChanged?.Invoke(next);
        }
    }
}
