using System.Collections;
using UnityEngine;
#if !UNITY_WEBGL
using Unity.WebRTC;
#endif

public class VoiceCallController : MonoBehaviour
{
#if !UNITY_WEBGL
    private AudioStreamTrack audioTrack;
#endif
    private AudioSource microphoneAudioSource;

#if !UNITY_WEBGL
    private RTCPeerConnection peerConnection;
    private RTCDataChannel dataChannel; // Optional for messaging
#endif

    private SignalingClient signalingClient; // Reference to WebSocket signaling client

    [System.Serializable]
    public class SignalingMessage
    {
        public string type;          // "offer", "answer", or "candidate"
        public string sdp;           // SDP for offer/answer
        public string candidate;     // ICE candidate string
        public string sdpMid;        // sdpMid
        public int sdpMLineIndex;    // sdpMLineIndex
    }

    private void Awake()
    {
        signalingClient = FindFirstObjectByType<SignalingClient>();
    }

    private void Start()
    {
        if (signalingClient != null)
        {
#if !UNITY_WEBGL
            signalingClient.OnMessageReceived += OnSignalingMessage;
#else
            Debug.Log("WebGL build: signaling message handling should be implemented via JS interop.");
#endif
        }
    }

    /// <summary>
    /// Called when "Start Call" button is clicked: sets up mic and peer connection.
    /// </summary>
    public void OnStartCallButtonClicked()
    {
        Debug.Log("Start Call button clicked!");

#if !UNITY_WEBGL || UNITY_EDITOR
        // Check microphone devices
        if (Microphone.devices.Length == 0)
        {
            Debug.LogError("No microphone found!");
            return;
        }

        string micDevice = Microphone.devices[0];
        AudioClip clip = Microphone.Start(micDevice, true, 1, 48000);

        if (microphoneAudioSource == null)
        {
            GameObject audioSourceGO = new GameObject("MicrophoneAudioSource");
            microphoneAudioSource = audioSourceGO.AddComponent<AudioSource>();
        }

        microphoneAudioSource.clip = clip;
        microphoneAudioSource.loop = true;
        microphoneAudioSource.Play();

#if !UNITY_WEBGL
        audioTrack = new AudioStreamTrack(microphoneAudioSource);
#endif

        Debug.Log("Microphone stream started (Editor/Standalone).");
#else
        // WebGL: mic handled automatically in browser WebRTC
        Debug.Log("WebGL build: mic handled by browser WebRTC.");
#endif

#if !UNITY_WEBGL
        CreatePeerConnection();
        StartCoroutine(CreateAndSendOffer());
#else
        Debug.Log("WebGL build: implement JS interop to create peer connection and send offer in browser.");
#endif
    }

#if !UNITY_WEBGL
    private void CreatePeerConnection()
    {
        var config = new RTCConfiguration
        {
            iceServers = new[] { new RTCIceServer { urls = new[] { "stun:stun.l.google.com:19302" } } }
        };

        peerConnection = new RTCPeerConnection(ref config);

        peerConnection.OnIceCandidate = candidate =>
        {
            if (candidate != null)
            {
                Debug.Log($"ICE Candidate generated: {candidate.Candidate}");
                if (signalingClient != null)
                {
                    var msg = new SignalingMessage
                    {
                        type = "candidate",
                        candidate = candidate.Candidate,
                        sdpMid = candidate.SdpMid,
                        sdpMLineIndex = candidate.SdpMLineIndex.GetValueOrDefault()
                    };
                    signalingClient.SendMessage(JsonUtility.ToJson(msg));
                }
            }
        };

        peerConnection.OnIceConnectionChange = state =>
        {
            Debug.Log($"ICE Connection State changed to: {state}");
        };

        peerConnection.OnTrack = e =>
        {
            if (e.Track.Kind == TrackKind.Audio)
            {
                Debug.Log("Received remote audio track");
                var remoteAudioSource = gameObject.AddComponent<AudioSource>();
                var remoteAudioTrack = e.Track as AudioStreamTrack;
                if (remoteAudioTrack != null)
                {
                    remoteAudioSource.SetTrack(remoteAudioTrack);
                    remoteAudioSource.Play();
                }
                else
                {
                    Debug.LogError("Failed to cast MediaStreamTrack to AudioStreamTrack");
                }
            }
        };

        if (audioTrack != null)
        {
            var transceiverInit = new RTCRtpTransceiverInit
            {
                direction = RTCRtpTransceiverDirection.SendOnly
            };

            var transceiver = peerConnection.AddTransceiver(TrackKind.Audio, transceiverInit);
            transceiver.Sender.ReplaceTrack(audioTrack);

            Debug.Log("Added local audio track using AddTransceiver and ReplaceTrack (WebRTC 3.x).");
        }
        else
        {
            Debug.LogError("Audio track not initialized.");
        }
    }

    // Coroutine to create SDP offer, set local description, and send offer over signaling
    private IEnumerator CreateAndSendOffer()
    {
        var offerOp = peerConnection.CreateOffer();
        yield return offerOp;

        if (offerOp.IsError)
        {
            Debug.LogError($"CreateOffer error: {offerOp.Error.message}");
            yield break;
        }

        var offerDesc = offerOp.Desc;
        var setLocalOp = peerConnection.SetLocalDescription(ref offerDesc);
        yield return setLocalOp;

        if (setLocalOp.IsError)
        {
            Debug.LogError($"SetLocalDescription error: {setLocalOp.Error.message}");
            yield break;
        }

        Debug.Log("Created and set local SDP offer.");

        if (signalingClient != null)
        {
            var offerMsg = new SignalingMessage
            {
                type = "offer",
                sdp = offerDesc.sdp
            };
            signalingClient.SendMessage(JsonUtility.ToJson(offerMsg));
        }
    }

    private void OnSignalingMessage(string json)
    {
        Debug.Log($"Received signaling message: {json}");
        SignalingMessage msg = JsonUtility.FromJson<SignalingMessage>(json);

        switch (msg.type)
        {
            case "offer":
                StartCoroutine(HandleReceivedOffer(msg.sdp));
                break;
            case "answer":
                StartCoroutine(HandleReceivedAnswer(msg.sdp));
                break;
            case "candidate":
                if (!string.IsNullOrEmpty(msg.candidate))
                {
                    var candidateInit = new RTCIceCandidateInit
                    {
                        candidate = msg.candidate,
                        sdpMid = msg.sdpMid,
                        sdpMLineIndex = msg.sdpMLineIndex
                    };
                    peerConnection.AddIceCandidate(new RTCIceCandidate(candidateInit));
                    Debug.Log("ICE candidate added.");
                }
                break;
            default:
                Debug.LogWarning($"Unknown signaling message type: {msg.type}");
                break;
        }
    }

    private IEnumerator HandleReceivedOffer(string sdp)
    {
        var desc = new RTCSessionDescription { type = RTCSdpType.Offer, sdp = sdp };
        var setRemoteOp = peerConnection.SetRemoteDescription(ref desc);
        yield return setRemoteOp;

        if (setRemoteOp.IsError)
        {
            Debug.LogError("Failed to set remote offer SDP.");
            yield break;
        }

        var answerOp = peerConnection.CreateAnswer();
        yield return answerOp;

        if (answerOp.IsError)
        {
            Debug.LogError("Failed to create answer.");
            yield break;
        }

        var answerDesc = answerOp.Desc;
        var setLocalOp = peerConnection.SetLocalDescription(ref answerDesc);
        yield return setLocalOp;

        if (setLocalOp.IsError)
        {
            Debug.LogError("Failed to set local answer SDP.");
            yield break;
        }

        if (signalingClient != null)
        {
            var answerMsg = new SignalingMessage
            {
                type = "answer",
                sdp = answerDesc.sdp
            };
            signalingClient.SendMessage(JsonUtility.ToJson(answerMsg));
            Debug.Log("Answer created and sent.");
        }
    }

    private IEnumerator HandleReceivedAnswer(string sdp)
    {
        var desc = new RTCSessionDescription { type = RTCSdpType.Answer, sdp = sdp };
        var setRemoteOp = peerConnection.SetRemoteDescription(ref desc);
        yield return setRemoteOp;

        if (setRemoteOp.IsError)
        {
            Debug.LogError("Failed to set remote answer SDP.");
        }
        else
        {
            Debug.Log("Answer set as remote description.");
        }
    }
#endif

    private void OnDestroy()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        if (microphoneAudioSource != null && Microphone.IsRecording(microphoneAudioSource.clip.name))
        {
            Microphone.End(microphoneAudioSource.clip.name);
        }

#if !UNITY_WEBGL
        if (audioTrack != null)
        {
            audioTrack.Dispose();
        }
#endif
#endif

#if !UNITY_WEBGL
        if (peerConnection != null)
        {
            peerConnection.Close();
            peerConnection.Dispose();
            peerConnection = null;
        }
#endif
    }
}
