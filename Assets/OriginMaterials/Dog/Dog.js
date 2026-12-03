(function (cjs, an) {

var p; // shortcut to reference prototypes
var lib={};var ss={};var img={};
lib.ssMetadata = [
		{name:"Dog_atlas_", frames: [[0,0,1363,1220]]},
		{name:"Dog_atlas_2", frames: [[1452,1166,559,327],[1365,610,634,554],[1365,0,606,608],[1452,1495,412,413],[750,1222,700,534],[0,1222,748,584],[0,0,1363,1220]]},
		{name:"Dog_atlas_3", frames: [[244,356,104,105],[0,0,406,354],[0,356,242,250],[338,570,104,105],[244,463,104,105],[350,356,104,105],[350,463,104,105],[169,608,167,252],[0,608,167,252]]}
];


// symbols:



(lib.CachedTexturedBitmap_1 = function() {
	this.initialize(ss["Dog_atlas_3"]);
	this.gotoAndStop(0);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_10 = function() {
	this.initialize(ss["Dog_atlas_2"]);
	this.gotoAndStop(0);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_11 = function() {
	this.initialize(ss["Dog_atlas_2"]);
	this.gotoAndStop(1);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_12 = function() {
	this.initialize(ss["Dog_atlas_3"]);
	this.gotoAndStop(1);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_13 = function() {
	this.initialize(ss["Dog_atlas_2"]);
	this.gotoAndStop(2);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_14 = function() {
	this.initialize(ss["Dog_atlas_2"]);
	this.gotoAndStop(3);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_15 = function() {
	this.initialize(ss["Dog_atlas_2"]);
	this.gotoAndStop(4);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_16 = function() {
	this.initialize(ss["Dog_atlas_2"]);
	this.gotoAndStop(5);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_17 = function() {
	this.initialize(ss["Dog_atlas_3"]);
	this.gotoAndStop(2);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_2 = function() {
	this.initialize(ss["Dog_atlas_3"]);
	this.gotoAndStop(3);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_3 = function() {
	this.initialize(ss["Dog_atlas_3"]);
	this.gotoAndStop(4);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_4 = function() {
	this.initialize(ss["Dog_atlas_3"]);
	this.gotoAndStop(5);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_5 = function() {
	this.initialize(ss["Dog_atlas_3"]);
	this.gotoAndStop(6);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_6 = function() {
	this.initialize(ss["Dog_atlas_3"]);
	this.gotoAndStop(7);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_7 = function() {
	this.initialize(ss["Dog_atlas_3"]);
	this.gotoAndStop(8);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_8 = function() {
	this.initialize(ss["Dog_atlas_"]);
	this.gotoAndStop(0);
}).prototype = p = new cjs.Sprite();



(lib.CachedTexturedBitmap_9 = function() {
	this.initialize(ss["Dog_atlas_2"]);
	this.gotoAndStop(6);
}).prototype = p = new cjs.Sprite();
// helper functions:

function mc_symbol_clone() {
	var clone = this._cloneProps(new this.constructor(this.mode, this.startPosition, this.loop));
	clone.gotoAndStop(this.currentFrame);
	clone.paused = this.paused;
	clone.framerate = this.framerate;
	return clone;
}

function getMCSymbolPrototype(symbol, nominalBounds, frameBounds) {
	var prototype = cjs.extend(symbol, cjs.MovieClip);
	prototype.clone = mc_symbol_clone;
	prototype.nominalBounds = nominalBounds;
	prototype.frameBounds = frameBounds;
	return prototype;
	}


(lib.Wing = function(mode,startPosition,loop) {
	this.initialize(mode,startPosition,loop,{});

	// 图层_1
	this.instance = new lib.CachedTexturedBitmap_17();
	this.instance.parent = this;
	this.instance.setTransform(-4.75,-0.3,0.5,0.5);

	this.timeline.addTween(cjs.Tween.get(this.instance).wait(1));

}).prototype = getMCSymbolPrototype(lib.Wing, new cjs.Rectangle(-4.7,-0.3,121,125), null);


(lib.MouthUp = function(mode,startPosition,loop) {
	this.initialize(mode,startPosition,loop,{});

	// 图层_1
	this.instance = new lib.CachedTexturedBitmap_16();
	this.instance.parent = this;
	this.instance.setTransform(-2.15,-2.25,0.5,0.5);

	this.timeline.addTween(cjs.Tween.get(this.instance).wait(1));

}).prototype = getMCSymbolPrototype(lib.MouthUp, new cjs.Rectangle(-2.1,-2.2,374,292), null);


(lib.MouthDown = function(mode,startPosition,loop) {
	this.initialize(mode,startPosition,loop,{});

	// 图层_1
	this.instance = new lib.CachedTexturedBitmap_15();
	this.instance.parent = this;
	this.instance.setTransform(-1.9,-8.05,0.5,0.5);

	this.timeline.addTween(cjs.Tween.get(this.instance).wait(1));

}).prototype = getMCSymbolPrototype(lib.MouthDown, new cjs.Rectangle(-1.9,-8,350,267), null);


(lib.Head = function(mode,startPosition,loop) {
	this.initialize(mode,startPosition,loop,{});

	// 图层_1
	this.instance = new lib.CachedTexturedBitmap_14();
	this.instance.parent = this;
	this.instance.setTransform(44.4,45.3,0.5,0.5);

	this.instance_1 = new lib.CachedTexturedBitmap_13();
	this.instance_1.parent = this;
	this.instance_1.setTransform(-4.05,-3.3,0.5,0.5);

	this.timeline.addTween(cjs.Tween.get({}).to({state:[{t:this.instance_1},{t:this.instance}]}).wait(1));

}).prototype = getMCSymbolPrototype(lib.Head, new cjs.Rectangle(-4,-3.3,303,304), null);


(lib.Flame = function(mode,startPosition,loop) {
	this.initialize(mode,startPosition,loop,{});

	// 图层_1
	this.instance = new lib.CachedTexturedBitmap_12();
	this.instance.parent = this;
	this.instance.setTransform(85.05,43.05,0.4922,0.4922);

	this.instance_1 = new lib.CachedTexturedBitmap_11();
	this.instance_1.parent = this;
	this.instance_1.setTransform(-0.25,-3.85,0.4922,0.4922);

	this.timeline.addTween(cjs.Tween.get({}).to({state:[{t:this.instance_1},{t:this.instance}]}).wait(1));

}).prototype = getMCSymbolPrototype(lib.Flame, new cjs.Rectangle(-0.2,-3.8,312,272.6), null);


(lib.EyeLid = function(mode,startPosition,loop) {
	this.initialize(mode,startPosition,loop,{});

	// 图层_1
	this.instance = new lib.CachedTexturedBitmap_10();
	this.instance.parent = this;
	this.instance.setTransform(-2.9,-5.65,0.5,0.5);

	this.timeline.addTween(cjs.Tween.get(this.instance).wait(1));

}).prototype = getMCSymbolPrototype(lib.EyeLid, new cjs.Rectangle(-2.9,-5.6,279.5,163.5), null);


// stage content:
(lib.Dog = function(mode,startPosition,loop) {
	this.initialize(mode,startPosition,loop,{});

	// Flame
	this.instance = new lib.Flame();
	this.instance.parent = this;
	this.instance.setTransform(320.75,384.05,1,1,0,0,0,306.5,132.1);

	this.timeline.addTween(cjs.Tween.get(this.instance).to({scaleX:1.0159,skewY:10.1282},2).to({skewY:-10.1282,y:384.1},3).to({scaleX:1,skewY:0,y:384.05},2).to({_off:true},1).wait(56));

	// EyeCover (mask)
	var mask = new cjs.Shape();
	mask._off = true;
	var mask_graphics_0 = new cjs.Graphics().p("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NAeIACABIBzA9IABABIACABIAQAKIABABIAcAUQAfAWAbAXIgMgNIgCgCIgPgPIBEA7IABABIABABIAPAPIABAAIAAAAIAvAzIAAABIABABIAcAhQAaAhAUAcIgEgEIAZAiIAAABIACADIAUAiIASAoIAaBHIAAAAIAEALIgHgXIAXA4IABAFIAAACIAFATIAAACIAGAUIAAACIABACIAEAOIABATIACAGIACAEIADAIIADAJIAEAgIAAAAIAAgBIABgDIAAAAIAAAAIAAAAIAAAAIABAFIABADIAAAAIAAAAIACALIAAABIAAABIABACIAAgBIAAAAIAAANIgCgNIAAgDIgBgDIABATIAAABIAAABIABAFIAAAAIAAAAIAAAAIAAAAIABgGIAIBkIAChGIABgBIAAgCIgBgDIgBhLIACAUIABACIgBgNIAAgCIAAgEIgCgDIgBgiIgBgFIAAABIAAACIAAAAIAAAAIgBgBIAAAAIAAAAIAAAAIgCgFIAAgBIAAgBIAAgBIgIgjIACgBIgLgqQAmCBAACRIAAAFIADgFIAFAtIADBNIAAgCIAAgBIgBABIgDAVIAAACIgRBbIAAABIgOAxIAAABQgBgBgGAQIgfBXIAAACIgFAIIgsBZIgBADQAAgBAAAAQAAAAAAAAQAAAAAAAAQgBAAAAABIgBABIgBABIgNASIgLASIgZAqQgGAIgHAIIgRAUIgDACIgzA5IAFgDIgQAQIgBAAIAAABIAAAAIgRARIgBAAIgrAnQgvAognAbQguAfgtAXQgtAXgsAQIAFgDIgKAFIgJAEIAGgDIgQAFIgBABIgCAAIgTAHIgCAAIgBABIgDAAIgBACIAWgHIgGACIgBABIgNADIgCABIgKAEIgaAKIgBABIgCAAQgMAEgJACIgXAEQgCgDgTAFIgJADQgBAAAAAAQAAgBAAAAQABAAABAAQAAgBACAAIgtAJIhOAIIhaAAgEAuRASUIgBgBIgBABIABAAIAAABIAAAAIAAAAIAAAAIABgBgEAleAkuIAAAAIAAAAgEAleAkuIABAAIgBAAIAAAAgEAuQASVIAAAAIAAAAIAAgBIgBAAIABgBIABABIgBABIAAAAgEAuRASUg");
	var mask_graphics_8 = new cjs.Graphics().p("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NAeIACABIBzA9IABABIACABIAQAKIABABIAcAUQAfAWAbAXIgMgNIgCgCIgPgPIBEA7IABABIABABIAPAPIABAAIAAAAIAvAzIAAABIABABIAcAhQAaAhAUAcIgEgEIAZAiIAAABIACADIAUAiIASAoIAaBHIAAAAIAEALIgHgXIAXA4IABAFIAAACIAFATIAAACIAGAUIAAACIABACIAEAOIABATIACAGIACAEIADAIIADAJIAEAgIAAAAIAAgBIABgDIAAAAIAAAAIAAAAIAAAAIABAFIABADIAAAAIAAAAIACALIAAABIAAABIABACIAAgBIAAAAIAAANIgCgNIAAgDIgBgDIABATIAAABIAAABIABAFIAAAAIAAAAIAAAAIAAAAIABgGIAIBkIAChGIABgBIAAgCIgBgDIgBhLIACAUIABACIgBgNIAAgCIAAgEIgCgDIgBgiIgBgFIAAABIAAACIAAAAIAAAAIgBgBIAAAAIAAAAIAAAAIgCgFIAAgBIAAgBIAAgBIgIgjIACgBIgLgqQAmCBAACRIAAAFIADgFIAFAtIADBNIAAgCIAAgBIgBABIgDAVIAAACIgRBbIAAABIgOAxIAAABQgBgBgGAQIgfBXIAAACIgFAIIgsBZIgBADQAAgBAAAAQAAAAAAAAQAAAAAAAAQgBAAAAABIgBABIgBABIgNASIgLASIgZAqQgGAIgHAIIgRAUIgDACIgzA5IAFgDIgQAQIgBAAIAAABIAAAAIgRARIgBAAIgrAnQgvAognAbQguAfgtAXQgtAXgsAQIAFgDIgKAFIgJAEIAGgDIgQAFIgBABIgCAAIgTAHIgCAAIgBABIgDAAIgBACIAWgHIgGACIgBABIgNADIgCABIgKAEIgaAKIgBABIgCAAQgMAEgJACIgXAEQgCgDgTAFIgJADQgBAAAAAAQAAgBAAAAQABAAABAAQAAgBACAAIgtAJIhOAIIhaAAgEAuRASUIgBgBIgBABIABAAIAAABIAAAAIAAAAIAAAAIABgBgEAleAkuIAAAAIAAAAgEAleAkuIABAAIgBAAIAAAAgEAuQASVIAAAAIAAAAIAAgBIgBAAIABgBIABABIgBABIAAAAgEAuRASUg");

	this.timeline.addTween(cjs.Tween.get(mask).to({graphics:mask_graphics_0,x:303.3977,y:239.9144}).wait(8).to({graphics:mask_graphics_8,x:303.3977,y:239.9144}).wait(56));

	// EyeLidUp
	this.instance_1 = new lib.EyeLid();
	this.instance_1.parent = this;
	this.instance_1.setTransform(517.8,291.3,1,1,5.7518,0,0,135.9,75.5);

	var maskedShapeInstanceList = [this.instance_1];

	for(var shapedInstanceItr = 0; shapedInstanceItr < maskedShapeInstanceList.length; shapedInstanceItr++) {
		maskedShapeInstanceList[shapedInstanceItr].mask = mask;
	}

	this.timeline.addTween(cjs.Tween.get(this.instance_1).wait(8).to({rotation:0,x:513,y:189.7},0).wait(11).to({y:308.65},2).to({y:189.7},2).wait(16).to({y:308.65},2).to({y:189.7},2).wait(16).to({y:308.65},2).to({y:189.7},2).wait(1));

	// EyeLidDown
	this.instance_2 = new lib.EyeLid();
	this.instance_2.parent = this;
	this.instance_2.setTransform(520.55,485.05,1,1,-6.2609,0,0,135.9,75.6);

	var maskedShapeInstanceList = [this.instance_2];

	for(var shapedInstanceItr = 0; shapedInstanceItr < maskedShapeInstanceList.length; shapedInstanceItr++) {
		maskedShapeInstanceList[shapedInstanceItr].mask = mask;
	}

	this.timeline.addTween(cjs.Tween.get(this.instance_2).wait(8).to({regY:75.5,rotation:0,x:521.65,y:571.15},0).wait(11).to({y:456.1},2).to({y:571.15},2).wait(16).to({y:456.1},2).to({y:571.15},2).wait(16).to({y:456.1},2).to({y:571.15},2).wait(1));

	// Eye
	this.instance_3 = new lib.CachedTexturedBitmap_1();
	this.instance_3.parent = this;
	this.instance_3.setTransform(546.9,362.05,0.5,0.5);

	this.instance_4 = new lib.CachedTexturedBitmap_2();
	this.instance_4.parent = this;
	this.instance_4.setTransform(546.9,362.05,0.5,0.5);

	this.instance_5 = new lib.CachedTexturedBitmap_3();
	this.instance_5.parent = this;
	this.instance_5.setTransform(447.55,310,0.5,0.5);

	this.instance_6 = new lib.CachedTexturedBitmap_4();
	this.instance_6.parent = this;
	this.instance_6.setTransform(457,412.9,0.5,0.5);

	this.instance_7 = new lib.CachedTexturedBitmap_5();
	this.instance_7.parent = this;
	this.instance_7.setTransform(546.9,362.05,0.5,0.5);

	var maskedShapeInstanceList = [this.instance_3,this.instance_4,this.instance_5,this.instance_6,this.instance_7];

	for(var shapedInstanceItr = 0; shapedInstanceItr < maskedShapeInstanceList.length; shapedInstanceItr++) {
		maskedShapeInstanceList[shapedInstanceItr].mask = mask;
	}

	this.timeline.addTween(cjs.Tween.get({}).to({state:[{t:this.instance_3}]}).to({state:[{t:this.instance_4}]},8).to({state:[{t:this.instance_5}]},13).to({state:[{t:this.instance_6}]},20).to({state:[{t:this.instance_7}]},20).wait(3));

	// Head
	this.instance_8 = new lib.Head();
	this.instance_8.parent = this;
	this.instance_8.setTransform(512,384,1,1,0,0,0,148.6,148.6);

	this.timeline.addTween(cjs.Tween.get(this.instance_8).wait(64));

	// Tail
	this.instance_9 = new lib.CachedTexturedBitmap_6();
	this.instance_9.parent = this;
	this.instance_9.setTransform(331.8,321.85,0.5,0.5);

	this.instance_10 = new lib.CachedTexturedBitmap_7();
	this.instance_10.parent = this;
	this.instance_10.setTransform(331.8,321.85,0.5,0.5);

	this.timeline.addTween(cjs.Tween.get({}).to({state:[{t:this.instance_9}]}).to({state:[{t:this.instance_10}]},8).wait(56));

	// MouthUp
	this.instance_11 = new lib.MouthUp();
	this.instance_11.parent = this;
	this.instance_11.setTransform(618.75,314.65,1,1,0,0,0,26.6,225.8);

	this.timeline.addTween(cjs.Tween.get(this.instance_11).to({rotation:-5.4567},3).to({rotation:0},4).wait(1).to({regX:26.7,rotation:32.4708,x:618.9,y:314.75},0).wait(56));

	// MouthDown
	this.instance_12 = new lib.MouthDown();
	this.instance_12.parent = this;
	this.instance_12.setTransform(603.15,469.65,1,1,0,0,0,19.9,79.4);

	this.timeline.addTween(cjs.Tween.get(this.instance_12).to({rotation:5.9487,y:469.6},3).to({rotation:0,y:469.65},4).wait(1).to({rotation:-27.7002},0).wait(56));

	// Wing2
	this.instance_13 = new lib.Wing();
	this.instance_13.parent = this;
	this.instance_13.setTransform(448.45,259.9,1,1,0,0,0,59.8,123);

	this.timeline.addTween(cjs.Tween.get(this.instance_13).to({regX:59.7,regY:123.1,rotation:-18.2423,x:448.4,y:260},3).to({regX:59.8,regY:123,rotation:0,x:448.45,y:259.9},4).wait(57));

	// Wing1
	this.instance_14 = new lib.Wing();
	this.instance_14.parent = this;
	this.instance_14.setTransform(445.55,512.25,1,1,0,180,0,59.8,123);

	this.timeline.addTween(cjs.Tween.get(this.instance_14).to({skewX:200.7053,skewY:20.7053,y:512.3},3).to({skewX:180,skewY:0,y:512.25},4).wait(57));

	// Paper
	this.instance_15 = new lib.CachedTexturedBitmap_8();
	this.instance_15.parent = this;
	this.instance_15.setTransform(328.4,56.65,0.5,0.5);

	this.timeline.addTween(cjs.Tween.get(this.instance_15).to({_off:true},8).wait(56));

	// Shadow
	this.instance_16 = new lib.CachedTexturedBitmap_9();
	this.instance_16.parent = this;
	this.instance_16.setTransform(328.4,77.15,0.5,0.5);

	this.timeline.addTween(cjs.Tween.get(this.instance_16).to({_off:true},8).wait(56));

}).prototype = p = new cjs.MovieClip();
p.nominalBounds = new cjs.Rectangle(521.7,438.8,510.79999999999995,248.40000000000003);
// library properties:
lib.properties = {
	id: '418DA93C2E91EF449D5289ABF6B90837',
	width: 1024,
	height: 768,
	fps: 30,
	color: "#FFFFFF",
	opacity: 1.00,
	manifest: [
		{src:"images/Dog_atlas_.png", id:"Dog_atlas_"},
		{src:"images/Dog_atlas_2.png", id:"Dog_atlas_2"},
		{src:"images/Dog_atlas_3.png", id:"Dog_atlas_3"}
	],
	preloads: []
};



// bootstrap callback support:

(lib.Stage = function(canvas) {
	createjs.Stage.call(this, canvas);
}).prototype = p = new createjs.Stage();

p.setAutoPlay = function(autoPlay) {
	this.tickEnabled = autoPlay;
}
p.play = function() { this.tickEnabled = true; this.getChildAt(0).gotoAndPlay(this.getTimelinePosition()) }
p.stop = function(ms) { if(ms) this.seek(ms); this.tickEnabled = false; }
p.seek = function(ms) { this.tickEnabled = true; this.getChildAt(0).gotoAndStop(lib.properties.fps * ms / 1000); }
p.getDuration = function() { return this.getChildAt(0).totalFrames / lib.properties.fps * 1000; }

p.getTimelinePosition = function() { return this.getChildAt(0).currentFrame / lib.properties.fps * 1000; }

an.bootcompsLoaded = an.bootcompsLoaded || [];
if(!an.bootstrapListeners) {
	an.bootstrapListeners=[];
}

an.bootstrapCallback=function(fnCallback) {
	an.bootstrapListeners.push(fnCallback);
	if(an.bootcompsLoaded.length > 0) {
		for(var i=0; i<an.bootcompsLoaded.length; ++i) {
			fnCallback(an.bootcompsLoaded[i]);
		}
	}
};

an.compositions = an.compositions || {};
an.compositions['418DA93C2E91EF449D5289ABF6B90837'] = {
	getStage: function() { return exportRoot.getStage(); },
	getLibrary: function() { return lib; },
	getSpriteSheet: function() { return ss; },
	getImages: function() { return img; }
};

an.compositionLoaded = function(id) {
	an.bootcompsLoaded.push(id);
	for(var j=0; j<an.bootstrapListeners.length; j++) {
		an.bootstrapListeners[j](id);
	}
}

an.getComposition = function(id) {
	return an.compositions[id];
}


an.makeResponsive = function(isResp, respDim, isScale, scaleType, domContainers) {		
	var lastW, lastH, lastS=1;		
	window.addEventListener('resize', resizeCanvas);		
	resizeCanvas();		
	function resizeCanvas() {			
		var w = lib.properties.width, h = lib.properties.height;			
		var iw = window.innerWidth, ih=window.innerHeight;			
		var pRatio = window.devicePixelRatio || 1, xRatio=iw/w, yRatio=ih/h, sRatio=1;			
		if(isResp) {                
			if((respDim=='width'&&lastW==iw) || (respDim=='height'&&lastH==ih)) {                    
				sRatio = lastS;                
			}				
			else if(!isScale) {					
				if(iw<w || ih<h)						
					sRatio = Math.min(xRatio, yRatio);				
			}				
			else if(scaleType==1) {					
				sRatio = Math.min(xRatio, yRatio);				
			}				
			else if(scaleType==2) {					
				sRatio = Math.max(xRatio, yRatio);				
			}			
		}			
		domContainers[0].width = w * pRatio * sRatio;			
		domContainers[0].height = h * pRatio * sRatio;			
		domContainers.forEach(function(container) {				
			container.style.width = w * sRatio + 'px';				
			container.style.height = h * sRatio + 'px';			
		});			
		stage.scaleX = pRatio*sRatio;			
		stage.scaleY = pRatio*sRatio;			
		lastW = iw; lastH = ih; lastS = sRatio;            
		stage.tickOnUpdate = false;            
		stage.update();            
		stage.tickOnUpdate = true;		
	}
}


})(createjs = createjs||{}, AdobeAn = AdobeAn||{});
var createjs, AdobeAn;