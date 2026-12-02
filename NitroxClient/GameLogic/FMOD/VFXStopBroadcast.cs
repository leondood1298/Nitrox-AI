using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace NitroxClient.GameLogic.FMOD;

/// <summary>
///     <c>VFXController.Stop</c> tells an effect to stop with <c>BroadcastMessage("Stop")</c>. An effect with a sound of its
///     own (the Aurora's fire before the explosion) has an <see cref="FMOD_CustomEmitter" />, whose only <c>Stop</c> takes
///     a stop mode: Unity cannot call it without one, logs "Failed to call function Stop" for each emitter and leaves the
///     sound playing until the effect is destroyed. Here the emitters are stopped as the effect meant them to be and every
///     other receiver gets the message as before.
/// </summary>
public static class VFXStopBroadcast
{
    private const BindingFlags INSTANCE_METHODS = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<(Type, string), MethodInfo?> receiverByType = [];

    public static void Broadcast(GameObject target, string methodName, SendMessageOptions options)
    {
        // Most effects have no sound: they keep the game's own broadcast
        if (!target.GetComponentInChildren<FMOD_CustomEmitter>())
        {
            target.BroadcastMessage(methodName, options);
            return;
        }

        // What BroadcastMessage reaches: every script on the active objects of the effect, enabled or not
        foreach (MonoBehaviour behaviour in target.GetComponentsInChildren<MonoBehaviour>())
        {
            if (!behaviour)
            {
                continue;
            }
            if (behaviour is FMOD_CustomEmitter emitter)
            {
                emitter.Stop();
                continue;
            }
            MethodInfo? receiver = GetReceiver(behaviour.GetType(), methodName);
            if (receiver == null)
            {
                continue;
            }
            try
            {
                receiver.Invoke(behaviour, null);
            }
            catch (TargetInvocationException ex)
            {
                Log.Error(ex.InnerException ?? ex, $"[{nameof(VFXStopBroadcast)}] {methodName} of {behaviour.GetType().Name} failed");
            }
        }
    }

    /// <summary>
    ///     The method a message of this name calls on a script of this type, as Unity finds it: the first of that name in the
    ///     type or its base types, whatever its visibility. Only one without parameters can be called by the message.
    /// </summary>
    internal static MethodInfo? GetReceiver(Type type, string methodName)
    {
        if (receiverByType.TryGetValue((type, methodName), out MethodInfo? cached))
        {
            return cached;
        }

        MethodInfo? found = null;
        for (Type? current = type; current != null && current != typeof(MonoBehaviour) && current != typeof(object); current = current.BaseType)
        {
            MethodInfo[] declared = Array.FindAll(current.GetMethods(INSTANCE_METHODS), method => method.Name == methodName);
            if (declared.Length > 0)
            {
                found = Array.Find(declared, method => method.GetParameters().Length == 0);
                break;
            }
        }
        receiverByType[(type, methodName)] = found;
        return found;
    }
}
