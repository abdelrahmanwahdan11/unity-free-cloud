mergeInto(LibraryManager.library, {
  MP_Init: function (gameObjectNamePtr) {
    var goName = UTF8ToString(gameObjectNamePtr);
    if (!window.SkyBridgeMP) {
      window.SkyBridgeMP = {
        goName: goName,
        peer: null,
        conn: null,
        peerId: "",
        roomCode: "",
        isHost: false,
        connected: false,
        loadingPeerJs: false,
        prefix: "skybridge-stunt-v4-",
        iceConfig: {
          iceServers: [
            { urls: "stun:stun.l.google.com:19302" },
            { urls: "stun:stun1.l.google.com:19302" },
            { urls: "stun:stun2.l.google.com:19302" },
            { urls: "stun:global.stun.twilio.com:3478" }
          ]
        },
        emit: function (msg) {
          try {
            if (window.unityInstance && window.unityInstance.SendMessage) {
              window.unityInstance.SendMessage(this.goName, "OnJsPeerEvent", msg);
            }
          } catch (e) {
            console.warn("[SkyBridgeMP] emit error", e);
          }
        },
        normalizeCode: function (raw) {
          return String(raw || "")
            .toUpperCase()
            .replace(/[^A-Z0-9]/g, "")
            .slice(0, 8);
        },
        ensurePeerJs: function (cb, onErr) {
          if (typeof window.Peer !== "undefined") {
            cb();
            return;
          }
          var cdns = [
            "https://unpkg.com/peerjs@1.5.4/dist/peerjs.min.js",
            "https://cdn.jsdelivr.net/npm/peerjs@1.5.4/dist/peerjs.min.js"
          ];
          var idx = 0;
          function tryLoad() {
            if (typeof window.Peer !== "undefined") {
              cb();
              return;
            }
            if (idx >= cdns.length) {
              onErr("Failed to load PeerJS library from CDN");
              return;
            }
            var s = document.createElement("script");
            s.src = cdns[idx++];
            s.async = true;
            s.onload = function () {
              if (typeof window.Peer !== "undefined") cb();
              else tryLoad();
            };
            s.onerror = function () {
              tryLoad();
            };
            document.head.appendChild(s);
          }
          tryLoad();
        },
        cleanup: function () {
          try {
            if (this.conn) {
              this.conn.removeAllListeners && this.conn.removeAllListeners();
              this.conn.close();
            }
          } catch (e) {}
          try {
            if (this.peer) {
              this.peer.removeAllListeners && this.peer.removeAllListeners();
              this.peer.destroy();
            }
          } catch (e) {}
          this.conn = null;
          this.peer = null;
          this.connected = false;
        },
        bindConn: function (conn) {
          var self = this;
          if (this.conn && this.conn !== conn) {
            try { this.conn.close(); } catch (e) {}
          }
          this.conn = conn;
          conn.on("open", function () {
            self.connected = true;
            self.emit("CONNECTED|" + (conn.peer || "peer"));
          });
          conn.on("data", function (data) {
            if (typeof data === "string") {
              self.emit("DATA|" + data);
            } else if (data && data.toString) {
              self.emit("DATA|" + String(data));
            }
          });
          conn.on("close", function () {
            if (self.conn === conn) {
              self.conn = null;
              self.connected = false;
              self.emit("DISCONNECTED|closed");
            }
          });
          conn.on("error", function (err) {
            self.emit("ERROR|conn|" + (err && err.message ? err.message : String(err)));
          });
        }
      };
    } else {
      window.SkyBridgeMP.goName = goName;
    }
  },

  MP_CreateRoom: function (roomCodePtr) {
    var mp = window.SkyBridgeMP;
    if (!mp) return;
    var rawCode = UTF8ToString(roomCodePtr);
    var norm = mp.normalizeCode(rawCode);
    mp.cleanup();
    mp.isHost = true;
    mp.roomCode = rawCode;
    mp.peerId = mp.prefix + norm;
    mp.emit("CONNECTING|" + rawCode);

    mp.ensurePeerJs(
      function () {
        try {
          var peer = new window.Peer(mp.peerId, {
            debug: 0,
            config: mp.iceConfig
          });
          mp.peer = peer;
          peer.on("open", function () {
            mp.emit("HOST_READY|" + rawCode);
          });
          peer.on("connection", function (conn) {
            mp.bindConn(conn);
          });
          peer.on("error", function (err) {
            var t = (err && err.type) ? err.type : "peer";
            var m = (err && err.message) ? err.message : String(err);
            mp.emit("ERROR|" + t + "|" + m);
          });
          peer.on("disconnected", function () {
            if (mp.peer && !mp.peer.destroyed) {
              try { mp.peer.reconnect(); } catch (e) {}
            }
          });
        } catch (e) {
          mp.emit("ERROR|init|" + String(e));
        }
      },
      function (errMsg) {
        mp.emit("ERROR|cdn|" + errMsg);
      }
    );
  },

  MP_JoinRoom: function (roomCodePtr) {
    var mp = window.SkyBridgeMP;
    if (!mp) return;
    var rawCode = UTF8ToString(roomCodePtr);
    var norm = mp.normalizeCode(rawCode);
    if (norm.length < 3) {
      mp.emit("ERROR|invalid|Room code too short");
      return;
    }
    mp.cleanup();
    mp.isHost = false;
    mp.roomCode = rawCode;
    var targetId = mp.prefix + norm;
    mp.emit("CONNECTING|" + rawCode);

    mp.ensurePeerJs(
      function () {
        try {
          var peer = new window.Peer(undefined, {
            debug: 0,
            config: mp.iceConfig
          });
          mp.peer = peer;
          peer.on("open", function () {
            var conn = peer.connect(targetId, {
              reliable: false,
              serialization: "raw"
            });
            mp.bindConn(conn);
          });
          peer.on("error", function (err) {
            var t = (err && err.type) ? err.type : "peer";
            var m = (err && err.message) ? err.message : String(err);
            mp.emit("ERROR|" + t + "|" + m);
          });
        } catch (e) {
          mp.emit("ERROR|init|" + String(e));
        }
      },
      function (errMsg) {
        mp.emit("ERROR|cdn|" + errMsg);
      }
    );
  },

  MP_SendPacket: function (msgPtr) {
    var mp = window.SkyBridgeMP;
    if (!mp || !mp.conn || !mp.conn.open) return;
    try {
      var msg = UTF8ToString(msgPtr);
      mp.conn.send(msg);
    } catch (e) {}
  },

  MP_Disconnect: function () {
    var mp = window.SkyBridgeMP;
    if (!mp) return;
    mp.cleanup();
    mp.roomCode = "";
    mp.isHost = false;
    mp.emit("DISCONNECTED|local");
  },

  MP_GetUrlRoomCode: function () {
    var code = "";
    try {
      var params = new URLSearchParams(window.location.search || "");
      code = params.get("room") || "";
    } catch (e) {}
    var len = lengthBytesUTF8(code) + 1;
    var buf = _malloc(len);
    stringToUTF8(code, buf, len);
    return buf;
  },

  MP_GetNowMs: function () {
    if (typeof performance !== "undefined" && performance.now) {
      return performance.now();
    }
    return Date.now();
  },

  MP_NotifyUIState: function (jsonPtr) {
    try {
      var json = UTF8ToString(jsonPtr);
      if (window.SkyBridgeUI && window.SkyBridgeUI.update) {
        window.SkyBridgeUI.update(JSON.parse(json));
      }
    } catch (e) {}
  },

  MP_CopyText: function (textPtr) {
    var text = UTF8ToString(textPtr);
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).catch(function () {});
        return 1;
      }
    } catch (e) {}
    try {
      var ta = document.createElement("textarea");
      ta.value = text;
      ta.style.position = "fixed";
      ta.style.opacity = "0";
      document.body.appendChild(ta);
      ta.select();
      document.execCommand("copy");
      document.body.removeChild(ta);
      return 1;
    } catch (e) {
      return 0;
    }
  },

  MP_ShareRoomLink: function (roomCodePtr) {
    var code = UTF8ToString(roomCodePtr);
    var url = "";
    try {
      var u = new URL(window.location.href);
      u.search = "?room=" + encodeURIComponent(code);
      u.hash = "";
      url = u.toString();
    } catch (e) {
      url = "?room=" + code;
    }
    try {
      if (navigator.share) {
        navigator.share({
          title: "تحدي توازن الجسر الفيزيائي 3D",
          text: "انضم إليّ الآن في السباق! كود الغرفة: " + code,
          url: url
        }).catch(function () {});
        return 1;
      }
    } catch (e) {}
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(url).catch(function () {});
        return 2;
      }
    } catch (e) {}
    try {
      var ta = document.createElement("textarea");
      ta.value = url;
      ta.style.position = "fixed";
      ta.style.opacity = "0";
      document.body.appendChild(ta);
      ta.select();
      document.execCommand("copy");
      document.body.removeChild(ta);
      return 2;
    } catch (e) {
      return 0;
    }
  },

  MP_Vibrate: function (ms) {
    try {
      if (navigator && navigator.vibrate) navigator.vibrate(Math.max(5, Math.min(200, ms | 0)));
    } catch (e) {}
  }
});
